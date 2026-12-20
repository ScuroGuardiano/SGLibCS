# ChrootFileProvider made using openat2 Linux syscall
> [!IMPORTANT]
> - It works only on Linux as it uses linux-exclusive `openat2` syscall.
> - It implements only `GetFileInfo` method, so it will only work for `.UseStaticFiles`.
> - It uses AI generated wrapper for LibC, which is currently implemented in a questionable way, to say the least.

## Path traversal
Path traversal is a classic, good old way to make your life miserable one day when
the bad guy exploits it and send this requests:
```http request
GET https://yourappwith3users.net/assets/../../home/seba/.secret_hentai_list.txt
```
Of course, .NET has `PhysicalFileProvider` that should protect you from this kind of stuff.
But we can do better. We can use Linux kernel itself to protect us from path traversal.

Linux has this syscall called [`chroot`](https://man7.org/linux/man-pages/man2/chroot.2.html)
that changes root directory of calling process to a chosen directory. This is great
as we can limit what our application can access. However, it sets root directory
for an ***entire application***. We want to chroot only our file provider.


## Say hello to [openat2](https://man7.org/linux/man-pages/man2/openat2.2.html) syscall

```c
long syscall(SYS_openat2, int dirfd, const char *path,
            struct open_how *how, size_t size);
```

This linux syscall allows us to open a file that's path is relative to a provided directory.
But notice the struct `open_how`. By using this struct we can tell Linux kernel how we want
to open a file.

There is one neat resolve method called: **`RESOLVE_IN_ROOT`**. From manual:
> The effect of this flag is as though the calling
> process had used chroot(2) to (temporarily) modify
> its root directory (to the directory referred to by
> dirfd).  However, unlike chroot(2) (which changes
> the filesystem root permanently for a process),
> RESOLVE_IN_ROOT allows a program to efficiently
> restrict path resolution on a per-open basis.

Amazing, this is what we want and this is what this project is using.

## Usage - standalone
```csharp
using var provider = ChrootFileProvider.Create("/srv/static");
var fileInfo = provider.GetFileInfo("logo.png");
using var fileStream = fileInfo.CreateReadStream();
// Use your stream
```

You can provide `ChrootFileProviderOptions` as a second argument,
[refer to their XML-doc](ScuroGuardiano.ChrootFileProvider/ChrootFileProviderOptions.cs),
you will figure out what each one does.

By default, they are pretty strict, you probably want to loosen some of them, depending on your requirements.

You also have two strategies to choose from, refer to [strategies docs](ScuroGuardiano.ChrootFileProvider/ChrootRootDirectoryStrategy.cs).

## Usage - ASP.NET Core
Install `ScuroGuardiano.ChrootFileProvider.AspNetCore`. Then you can use it like so:

```csharp
app.UseChrootStaticFiles("/srv/static/assets", "/assets");
```

you can also pass configuration lambda
```csharp
app.UseChrootStaticFiles("/srv/static/assets", "/assets", (chrootFileProviderOptions, staticFileOptions) => 
{
    chrootFileProviderOptions.ResolveNoSymlinks = true;
    chrootFileProviderOptions.RetriesOnEagain = 10;
});
```

# LICENSE
MIT