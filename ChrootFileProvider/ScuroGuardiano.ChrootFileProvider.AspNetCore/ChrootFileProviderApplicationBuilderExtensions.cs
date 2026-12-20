using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ScuroGuardiano.ChrootFileProvider.AspNetCore;

public static class ChrootFileProviderApplicationBuilderExtensions
{
    extension(IApplicationBuilder app)
    {
        public IApplicationBuilder UseChrootStaticFiles(string rootPath, string requestPath)
        {
            return app.UseChrootStaticFiles(rootPath, requestPath, null);
        }

        public IApplicationBuilder UseChrootStaticFiles(string rootPath, string requestPath, Action<ChrootFileProviderOptions, StaticFileOptions>? configure)
        {
            ArgumentNullException.ThrowIfNull(app);

            var chrootOptions = new ChrootFileProviderOptions();
            var staticFileOptions = new StaticFileOptions();
            configure?.Invoke(chrootOptions, staticFileOptions);

            staticFileOptions.RequestPath = requestPath;

            var provider = ChrootFileProvider.Create(rootPath, chrootOptions);
            try
            {
                staticFileOptions.FileProvider = provider;

                var lifetime = app.ApplicationServices.GetService<IHostApplicationLifetime>();
                lifetime?.ApplicationStopped.Register(provider.Dispose);

                return app.UseStaticFiles(staticFileOptions);
            }
            catch
            {
                provider.Dispose();
                throw;
            }
        }
    }
}
