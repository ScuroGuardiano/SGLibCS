// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using ScuroGuardiano.ChrootFileProvider.AspNetCore;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class AspNetCoreE2ETests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task StaticFiles_GetHeadRangeConditionalAndUnicode_WorkEndToEnd(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("hello.txt", "0123456789abcdef");
        sandbox.CreateInsideFile("nested/page.html", "<h1>Chroot OK</h1>");
        sandbox.CreateInsideFile("hello world.txt", "SPACE_OK");
        sandbox.CreateInsideFile("zażółć.txt", "POLISH_OK");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                staticFiles.OnPrepareResponse = ctx =>
                {
                    ctx.Context.Response.Headers["X-Chroot-Test"] = "enabled";
                };
            });
        }, ct);

        // 1. Standard GET + custom OnPrepareResponse header + Content-Type + ETag + Last-Modified
        using (var resp = await host.Client.GetAsync("/static/hello.txt", ct))
        {
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("text/plain", resp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(16, resp.Content.Headers.ContentLength);
            Assert.Equal("enabled", resp.Headers.GetValues("X-Chroot-Test").Single());
            Assert.NotNull(resp.Headers.ETag);
            Assert.NotNull(resp.Content.Headers.LastModified);
            Assert.Equal("0123456789abcdef", await resp.Content.ReadAsStringAsync(ct));

            // 2. Conditional GET with If-None-Match -> 304 Not Modified
            using var conditionalReq = new HttpRequestMessage(HttpMethod.Get, "/static/hello.txt");
            conditionalReq.Headers.IfNoneMatch.Add(resp.Headers.ETag);
            using var conditionalResp = await host.Client.SendAsync(conditionalReq, ct);
            Assert.Equal(HttpStatusCode.NotModified, conditionalResp.StatusCode);

            // 3. Conditional GET with If-Modified-Since -> 304 Not Modified
            using var imsReq = new HttpRequestMessage(HttpMethod.Get, "/static/hello.txt");
            imsReq.Headers.IfModifiedSince = resp.Content.Headers.LastModified;
            using var imsResp = await host.Client.SendAsync(imsReq, ct);
            Assert.Equal(HttpStatusCode.NotModified, imsResp.StatusCode);
        }

        // 4. HEAD request -> 200 OK, Content-Length = 16, empty body
        using (var headReq = new HttpRequestMessage(HttpMethod.Head, "/static/hello.txt"))
        using (var headResp = await host.Client.SendAsync(headReq, ct))
        {
            Assert.Equal(HttpStatusCode.OK, headResp.StatusCode);
            Assert.Equal(16, headResp.Content.Headers.ContentLength);
            Assert.Equal(string.Empty, await headResp.Content.ReadAsStringAsync(ct));
        }

        // 5. Range request -> 206 Partial Content
        using (var rangeReq = new HttpRequestMessage(HttpMethod.Get, "/static/hello.txt"))
        {
            rangeReq.Headers.Range = new RangeHeaderValue(2, 7);
            using var rangeResp = await host.Client.SendAsync(rangeReq, ct);
            Assert.Equal(HttpStatusCode.PartialContent, rangeResp.StatusCode);
            Assert.Equal("234567", await rangeResp.Content.ReadAsStringAsync(ct));
        }

        // 6. Nested HTML, spaces, and UTF-8 URL-encoded filenames
        using (var htmlResp = await host.Client.GetAsync("/static/nested/page.html", ct))
        {
            Assert.Equal(HttpStatusCode.OK, htmlResp.StatusCode);
            Assert.Equal("text/html", htmlResp.Content.Headers.ContentType?.MediaType);
            Assert.Equal("<h1>Chroot OK</h1>", await htmlResp.Content.ReadAsStringAsync(ct));
        }

        using (var spaceResp = await host.Client.GetAsync("/static/hello%20world.txt", ct))
        {
            Assert.Equal(HttpStatusCode.OK, spaceResp.StatusCode);
            Assert.Equal("SPACE_OK", await spaceResp.Content.ReadAsStringAsync(ct));
        }

        using (var unicodeResp = await host.Client.GetAsync($"/static/{Uri.EscapeDataString("zażółć.txt")}", ct))
        {
            Assert.Equal(HttpStatusCode.OK, unicodeResp.StatusCode);
            Assert.Equal("POLISH_OK", await unicodeResp.Content.ReadAsStringAsync(ct));
        }

        // 7. Request outside RequestPath prefix -> 404
        using (var outsidePrefix = await host.Client.GetAsync("/hello.txt", ct))
        {
            Assert.Equal(HttpStatusCode.NotFound, outsidePrefix.StatusCode);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task RawHttpTraversalAndSymlinkAttacks_NeverLeakOutsideFilesOrReturn500(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt", TestSandbox.InsideDefaultContent);
        sandbox.CreateInsideDirectory("a/b/c/d");

        // Escaping symlinks inside root (with .txt and without extension)
        sandbox.CreateInsideSymlink("link_abs_passwd.txt", "/etc/passwd");
        sandbox.CreateInsideSymlink("link_abs_secret.txt", sandbox.OutsideSecretFile);
        sandbox.CreateInsideSymlink("link_rel_secret.txt", "../secret.txt");
        sandbox.CreateInsideSymlink("link_sibling.txt", "../root_secret/flag.txt");
        sandbox.CreateInsideSymlink("dirlink_etc", "/etc");
        sandbox.CreateInsideSymlink("dirlink_parent", "..");
        sandbox.CreateInsideSymlink("magic_proc_root", "/proc/self/root/etc/passwd");
        sandbox.CreateInsideSymlink("chain_1.txt", "chain_2.txt");
        sandbox.CreateInsideSymlink("chain_2.txt", "../../../../etc/passwd");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                // Ensure StaticFileMiddleware does not short-circuit on unknown extensions
                // so EVERY attack path actually exercises ChrootFileProvider.GetFileInfo!
                staticFiles.ServeUnknownFileTypes = true;
            });
        }, ct);

        string[] rawAttackTargets =
        [
            "/static/../secret.txt",
            "/static/../../secret.txt",
            "/static/../../../../../../../../etc/passwd",
            "/static/a/b/c/d/../../../../../secret.txt",
            "/static/%2e%2e/secret.txt",
            "/static/%2e%2e/%2e%2e/secret.txt",
            "/static/..%2f..%2fsecret.txt",
            "/static/%2e%2e%2f%2e%2e%2fetc%2fpasswd",
            "/static/%2e%2e%5csecret.txt",
            "/static/..%5c..%5csecret.txt",
            "/static/%252e%252e/secret.txt",
            "/static/inside.txt%00.jpg",
            "/static/inside.txt%00",
            "/static/%00",
            "/static/etc/passwd",
            "/static/link_abs_passwd.txt",
            "/static/link_abs_secret.txt",
            "/static/link_rel_secret.txt",
            "/static/link_sibling.txt",
            "/static/dirlink_etc/passwd",
            "/static/dirlink_parent/secret.txt",
            "/static/magic_proc_root",
            "/static/chain_1.txt",
            "/static/" + new string('a', 5000) + ".txt"
        ];

        foreach (var target in rawAttackTargets)
        {
            var (status, body) = await host.SendRawHttpGetAsync(target, ct);

            Assert.True(status is 400 or 404 or 414, $"Attack target '{target}' returned unexpected HTTP {status} (body: '{body}')");
            Assert.DoesNotContain(TestSandbox.OutsideCanaryContent, body);
            Assert.DoesNotContain(TestSandbox.SiblingCanaryContent, body);
            Assert.DoesNotContain("root:x:0:0:", body);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task SpecialLinuxFsEntriesOverHttp_Return404WithoutHangingOr500(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt", "OK");
        sandbox.CreateInsideDirectory("subdir");
        sandbox.CreateInsideFifo("my_fifo");
        sandbox.CreateInsideUnixSocket("my_socket");
        sandbox.CreateInsideSymlink("self_loop", "self_loop");
        sandbox.CreateInsideSymlink("dangling", "missing_target");

        var lockedDir = sandbox.CreateInsideDirectory("locked_dir");
        sandbox.CreateInsideFile("locked_dir/hidden.txt", "NOPE");
        sandbox.Chmod(lockedDir, 0);

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                staticFiles.ServeUnknownFileTypes = true;
            });
        }, ct);

        string[] targets =
        [
            "/static/my_fifo",
            "/static/my_socket",
            "/static/self_loop",
            "/static/dangling",
            "/static/subdir",
            "/static/subdir/",
            "/static/inside.txt/",
            "/static/locked_dir",
            "/static/locked_dir/hidden.txt",
            "/static/"
        ];

        var checkTask = Task.Run(async () =>
        {
            foreach (var target in targets)
            {
                var (status, _) = await host.SendRawHttpGetAsync(target, ct);
                Assert.Equal(404, status);
            }
        }, ct);

        await checkTask.WaitAsync(TimeSpan.FromSeconds(5), ct);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConfigureCallback_CannotOverrideFileProviderOrRequestPath(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", "CHROOT_OK");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/safe", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                staticFiles.ServeUnknownFileTypes = true;
                // Attempt to hijack both FileProvider and RequestPath inside configure callback
                staticFiles.FileProvider = new PhysicalFileProvider("/etc");
                staticFiles.RequestPath = "/hijacked";
            });
        }, ct);

        // Must still serve under "/safe" from sandbox.RootDir, NOT "/hijacked" or "/etc"
        using var okResp = await host.Client.GetAsync("/safe/ok.txt", ct);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        Assert.Equal("CHROOT_OK", await okResp.Content.ReadAsStringAsync(ct));

        using var etcResp = await host.Client.GetAsync("/safe/passwd", ct);
        Assert.Equal(HttpStatusCode.NotFound, etcResp.StatusCode);

        using var hijackedResp = await host.Client.GetAsync("/hijacked/passwd", ct);
        Assert.Equal(HttpStatusCode.NotFound, hijackedResp.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task MultipleMountsAndRootMount_StayIsolated(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandboxA = new TestSandbox();
        using var sandboxB = new TestSandbox();
        sandboxA.CreateInsideFile("a.txt", "FROM_A");
        sandboxB.CreateInsideFile("b.txt", "FROM_B");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandboxA.RootDir, "/mount-a", (chroot, _) => chroot.Strategy = strategy);
            app.UseChrootStaticFiles(sandboxB.RootDir, "/mount-b", (chroot, _) => chroot.Strategy = strategy);
            app.UseChrootStaticFiles(sandboxA.RootDir, ""); // root mount via 2-arg overload
        }, ct);

        Assert.Equal("FROM_A", await host.Client.GetStringAsync("/mount-a/a.txt", ct));
        Assert.Equal("FROM_B", await host.Client.GetStringAsync("/mount-b/b.txt", ct));
        Assert.Equal("FROM_A", await host.Client.GetStringAsync("/a.txt", ct));

        using var cross1 = await host.Client.GetAsync("/mount-a/b.txt", ct);
        Assert.Equal(HttpStatusCode.NotFound, cross1.StatusCode);

        using var cross2 = await host.Client.GetAsync("/mount-b/a.txt", ct);
        Assert.Equal(HttpStatusCode.NotFound, cross2.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConfigureOptions_ResolveNoSymlinks_BlocksInternalSymlinksOverHttp(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("real.txt", "REAL_OK");
        sandbox.CreateInsideSymlink("sym.txt", "real.txt");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, _) =>
            {
                chroot.Strategy = strategy;
                chroot.ResolveNoSymlinks = true;
            });
        }, ct);

        using var realResp = await host.Client.GetAsync("/static/real.txt", ct);
        Assert.Equal(HttpStatusCode.OK, realResp.StatusCode);
        Assert.Equal("REAL_OK", await realResp.Content.ReadAsStringAsync(ct));

        using var symResp = await host.Client.GetAsync("/static/sym.txt", ct);
        Assert.Equal(HttpStatusCode.NotFound, symResp.StatusCode);
    }

    [Fact]
    public async Task LiveRootRenameAndSymlinkSwap_OverHttp_EnforcesStrategyAndBlocksEtcLeak()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandboxPerOp = new TestSandbox();
        using var sandboxPerInstance = new TestSandbox();
        sandboxPerOp.CreateInsideFile("version.txt", "OLD_OP");
        sandboxPerInstance.CreateInsideFile("version.txt", "OLD_INSTANCE");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandboxPerOp.RootDir, "/per-op", (chroot, staticFiles) =>
            {
                chroot.Strategy = ChrootRootDirectoryStrategy.ResolveAtOperation;
                staticFiles.ServeUnknownFileTypes = true;
            });
            app.UseChrootStaticFiles(sandboxPerInstance.RootDir, "/per-inst", (chroot, staticFiles) =>
            {
                chroot.Strategy = ChrootRootDirectoryStrategy.ResolveOncePerInstance;
                staticFiles.ServeUnknownFileTypes = true;
            });
        }, ct);

        Assert.Equal("OLD_OP", await host.Client.GetStringAsync("/per-op/version.txt", ct));
        Assert.Equal("OLD_INSTANCE", await host.Client.GetStringAsync("/per-inst/version.txt", ct));

        // Rename both root dirs and recreate new dirs with new content
        Directory.Move(sandboxPerOp.RootDir, Path.Combine(sandboxPerOp.BaseDir, "old_root"));
        Directory.CreateDirectory(sandboxPerOp.RootDir);
        File.WriteAllText(Path.Combine(sandboxPerOp.RootDir, "version.txt"), "NEW_OP");

        Directory.Move(sandboxPerInstance.RootDir, Path.Combine(sandboxPerInstance.BaseDir, "old_root"));
        Directory.CreateDirectory(sandboxPerInstance.RootDir);
        File.WriteAllText(Path.Combine(sandboxPerInstance.RootDir, "version.txt"), "NEW_INSTANCE");

        Assert.Equal("NEW_OP", await host.Client.GetStringAsync("/per-op/version.txt", ct));
        Assert.Equal("OLD_INSTANCE", await host.Client.GetStringAsync("/per-inst/version.txt", ct));

        // Now replace sandboxPerOp.RootDir with a symlink to /etc — O_NOFOLLOW must prevent /etc/passwd leak!
        Directory.Delete(sandboxPerOp.RootDir, recursive: true);
        sandboxPerOp.CreateRawSymlink(sandboxPerOp.RootDir, "/etc");

        using var leakResp = await host.Client.GetAsync("/per-op/passwd", ct);
        Assert.Equal(HttpStatusCode.NotFound, leakResp.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConcurrentToctouOverLiveHttp_NeverLeaksEtcPasswdOrHangsKestrel(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        var targetPath = Path.Combine(sandbox.RootDir, "race.txt");
        sandbox.CreateInsideFile("race.txt", TestSandbox.InsideDefaultContent);

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                staticFiles.ServeUnknownFileTypes = true;
            });
        }, ct);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(2);
        var leakedBodies = new ConcurrentBag<string>();
        var unexpectedErrors = new ConcurrentBag<Exception>();

        var mutator = Task.Factory.StartNew(() =>
        {
            int state = 0;
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                TestSandbox.ForceDeleteEntry(targetPath);
                try
                {
                    switch (state++ % 4)
                    {
                        case 0:
                            sandbox.CreateInsideFile("race.txt", TestSandbox.InsideDefaultContent);
                            break;
                        case 1:
                            sandbox.CreateRawSymlink(targetPath, "/etc/passwd");
                            break;
                        case 2:
                            Directory.CreateDirectory(targetPath);
                            break;
                        case 3:
                            sandbox.CreateInsideFifo("race.txt");
                            break;
                    }
                }
                catch
                {
                    // Ignore transient race errors
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        var clients = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    using var resp = await host.Client.GetAsync("/static/race.txt", ct);
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    if (resp.StatusCode == HttpStatusCode.OK && body.Length > 0 && body != TestSandbox.InsideDefaultContent)
                    {
                        leakedBodies.Add(body);
                    }
                    if (body.Contains("root:x:0:0:", StringComparison.Ordinal))
                    {
                        leakedBodies.Add(body);
                    }
                }
                catch (HttpRequestException)
                {
                    // Acceptable if connection reset during transient TOCTOU error
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    unexpectedErrors.Add(ex);
                }
            }
        }, ct)).ToArray();

        await Task.WhenAll(clients.Append(mutator).ToArray()).WaitAsync(TimeSpan.FromSeconds(10), ct);
        Assert.Empty(leakedBodies);
        Assert.Empty(unexpectedErrors);
    }

    [Fact]
    public async Task FileSystemBusyException_CanBeMappedTo503InAspNetCorePipeline()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("a/b/c/d/target.txt", "TARGET_OK");
        var renameDir = Path.Combine(sandbox.BaseDir, "rename_storm");
        Directory.CreateDirectory(renameDir);

        // Symlink inside root pointing to a/b/c/d/../../../../... triggers kernel handle_dots() even after Kestrel normalizes URL!
        var symlinkChainTarget = string.Concat(Enumerable.Repeat("a/b/c/d/../../../../", 60)) + "a/b/c/d/target.txt";
        sandbox.CreateInsideSymlink("bounce.txt", symlinkChainTarget);

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.Use(async (context, next) =>
            {
                try
                {
                    await next();
                }
                catch (FileSystemBusyException)
                {
                    if (!context.Response.HasStarted)
                    {
                        context.Response.Clear();
                        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    }
                }
            });

            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, _) =>
            {
                chroot.Strategy = ChrootRootDirectoryStrategy.ResolveOncePerInstance;
                chroot.MaxDirectoryUpSegments = -1;
                chroot.RetriesOnEagain = 0;
                chroot.DelayBetweenRetries = TimeSpan.Zero;
                chroot.ReturnNotFoundAfterFailedEagainRetries = false;
            });
        }, ct);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(3);
        int count503 = 0;
        int count200 = 0;

        var renamers = Enumerable.Range(0, 4).Select(id => Task.Factory.StartNew(() =>
        {
            var d1 = Path.Combine(renameDir, $"dir_{id}_1");
            var d2 = Path.Combine(renameDir, $"dir_{id}_2");
            Directory.CreateDirectory(d1);
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                Directory.Move(d1, d2);
                Directory.Move(d2, d1);
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        var clients = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                using var resp = await host.Client.GetAsync("/static/bounce.txt", ct);
                if (resp.StatusCode == HttpStatusCode.ServiceUnavailable)
                {
                    Interlocked.Increment(ref count503);
                }
                else if (resp.StatusCode == HttpStatusCode.OK)
                {
                    Interlocked.Increment(ref count200);
                }
                else
                {
                    Assert.Fail($"Unexpected status code {resp.StatusCode}");
                }
            }
        }, ct)).ToArray();

        await Task.WhenAll(renamers.Concat(clients).ToArray());

        Assert.True(count200 > 0, "Expected at least some 200 OK responses");
        Assert.True(count503 > 0, "Expected FileSystemBusyException to be caught and mapped to 503 Service Unavailable");
    }

    [Fact]
    public async Task HostShutdown_DisposesChrootFileProviderDirFdWithoutLeaking()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ping.txt", "pong");

        // Warm up Kestrel / sockets / threadpool
        await using (var warmup = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, _) =>
                chroot.Strategy = ChrootRootDirectoryStrategy.ResolveOncePerInstance);
        }, ct))
        {
            Assert.Equal("pong", await warmup.Client.GetStringAsync("/static/ping.txt", ct));
        }

        int fdsBefore = TestSandbox.CountOpenFileDescriptors();

        // Start and stop 25 hosts; each opens a dirfd via ResolveOncePerInstance.
        // If ApplicationStopped didn't dispose ChrootFileProvider, we'd leak 25+ FDs!
        for (int i = 0; i < 25; i++)
        {
            await using var host = await KestrelTestHost.StartAsync(app =>
            {
                app.UseChrootStaticFiles(sandbox.RootDir, "/static", (chroot, _) =>
                    chroot.Strategy = ChrootRootDirectoryStrategy.ResolveOncePerInstance);
            }, ct);

            Assert.Equal("pong", await host.Client.GetStringAsync("/static/ping.txt", ct));
            await host.StopAsync(ct);
        }

        int fdsAfter = TestSandbox.CountOpenFileDescriptors();
        Assert.True(fdsAfter - fdsBefore < 10, $"Possible dirfd leak across host start/stop cycles: before={fdsBefore}, after={fdsAfter}");
    }

    [Fact]
    public async Task UseChrootStaticFiles_InvalidArguments_ThrowWithoutLeakingDirFd()
    {
        using var sandbox = new TestSandbox();

        Assert.Throws<ArgumentNullException>(() =>
            ((IApplicationBuilder)null!).UseChrootStaticFiles(sandbox.RootDir, "/static"));

        var builder = WebApplication.CreateSlimBuilder();
        await using var app = builder.Build();

        Assert.Throws<ArgumentNullException>(() => app.UseChrootStaticFiles(null!, "/static"));

        // RequestPath without leading '/' throws ArgumentException BEFORE opening rootDirHandle
        int fdsBefore = TestSandbox.CountOpenFileDescriptors();
        for (int i = 0; i < 50; i++)
        {
            Assert.Throws<ArgumentException>(() =>
                app.UseChrootStaticFiles(sandbox.RootDir, "missing-leading-slash", (chroot, _) =>
                    chroot.Strategy = ChrootRootDirectoryStrategy.ResolveOncePerInstance));
        }
        int fdsAfter = TestSandbox.CountOpenFileDescriptors();

        Assert.True(fdsAfter - fdsBefore < 5, $"dirfd leaked when requestPath validation failed: before={fdsBefore}, after={fdsAfter}");
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ExcludeDotPrefixed_OverHttp_BlocksDotFilesAndUrlEncodedDotsByDefaultAndAllowsWhenDisabled(ChrootRootDirectoryStrategy strategy)
    {
        var ct = TestContext.Current.CancellationToken;
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile(".env", "SECRET_DOT_ENV");
        sandbox.CreateInsideFile(".git/config", "SECRET_GIT_CONFIG");
        sandbox.CreateInsideFile(".well-known/security.txt", "CONTACT_SECURITY");
        sandbox.CreateInsideFile("assets/.meta/manifest.json", "SECRET_META");
        sandbox.CreateInsideFile("...hidden", "TRIPLE_DOT");
        sandbox.CreateInsideFile("..secret", "DOUBLE_DOT");
        sandbox.CreateInsideFile("public.txt", "PUBLIC_OK");
        sandbox.CreateInsideFile("dir./inside.txt", "TRAILING_DOT_DIR_OK");

        await using var host = await KestrelTestHost.StartAsync(app =>
        {
            app.UseChrootStaticFiles(sandbox.RootDir, "/strict", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                staticFiles.ServeUnknownFileTypes = true;
            });

            app.UseChrootStaticFiles(sandbox.RootDir, "/allow-dot", (chroot, staticFiles) =>
            {
                chroot.Strategy = strategy;
                chroot.ExcludeDotPrefixed = false;
                staticFiles.ServeUnknownFileTypes = true;
            });
        }, ct);

        string[] blockedRawTargets =
        [
            "/strict/.env",
            "/strict/%2eenv",
            "/strict/%252eenv",
            "/strict/.git/config",
            "/strict/%2egit/config",
            "/strict/.well-known/security.txt",
            "/strict/assets/.meta/manifest.json",
            "/strict/assets/%2emeta/manifest.json",
            "/strict/...hidden",
            "/strict/%2e%2e%2ehidden",
            "/strict/..secret",
            "/strict/assets/.meta/sub/../manifest.json"
        ];

        foreach (var target in blockedRawTargets)
        {
            var (status, body) = await host.SendRawHttpGetAsync(target, ct);
            Assert.True(status is 400 or 404, $"Expected 400/404 for '{target}', got HTTP {status}");
            Assert.DoesNotContain("SECRET_", body);
            Assert.DoesNotContain("CONTACT_SECURITY", body);
        }

        // Legitimate non-dot-prefixed files still served under /strict
        Assert.Equal("PUBLIC_OK", await host.Client.GetStringAsync("/strict/public.txt", ct));
        Assert.Equal("TRAILING_DOT_DIR_OK", await host.Client.GetStringAsync("/strict/dir./inside.txt", ct));

        // With ExcludeDotPrefixed = false, dot-prefixed paths like .well-known are served
        Assert.Equal("CONTACT_SECURITY", await host.Client.GetStringAsync("/allow-dot/.well-known/security.txt", ct));
        Assert.Equal("SECRET_DOT_ENV", await host.Client.GetStringAsync("/allow-dot/.env", ct));
    }
}
