using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.StaticFiles.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ScuroGuardiano.ChrootFileProvider.AspNetCore;

/// <summary>
/// Extensions for <see cref="IApplicationBuilder"/> to use <see cref="ChrootFileProvider"/>
/// </summary>
public static class ChrootFileProviderApplicationBuilderExtensions
{
    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Registers <see cref="StaticFileExtensions.UseStaticFiles(IApplicationBuilder, StaticFileOptions)"/> with
        /// <see cref="ChrootFileProvider"/> using default <see cref="ChrootFileProviderOptions"/>
        /// </summary>
        /// <param name="rootPath">Path in filesystem where static files you want to serve are located</param>
        /// <param name="requestPath">Request path under which static files shall be available. Request path must start from <c>/</c></param>
        /// <returns>
        /// <see cref="IApplicationBuilder"/> returned from call to <see cref="StaticFileExtensions.UseStaticFiles(IApplicationBuilder, StaticFileOptions)"/>
        /// </returns>
        public IApplicationBuilder UseChrootStaticFiles(string rootPath, [StringSyntax("Route")] string requestPath)
        {
            return app.UseChrootStaticFiles(rootPath, requestPath, null);
        }

        /// <summary>
        /// Registers <see cref="StaticFileExtensions.UseStaticFiles(IApplicationBuilder, StaticFileOptions)"/> with
        /// configuration delegate, to configure <see cref="ChrootFileProviderOptions"/> and <see cref="StaticFileOptions"/>
        /// </summary>
        /// <param name="rootPath">Path in filesystem where static files you want to serve are located</param>
        /// <param name="requestPath">Request path under which static files shall be available. Request path must start from <c>/</c></param>
        /// <param name="configure">Configuration lambda for <see cref="ChrootFileProviderOptions"/> and <see cref="StaticFileOptions"/></param>
        /// <returns>
        /// <see cref="IApplicationBuilder"/> returned from call to <see cref="StaticFileExtensions.UseStaticFiles(IApplicationBuilder, StaticFileOptions)"/>
        /// </returns>
        /// <exception cref="ArgumentNullException"/>
        ///
        /// <remarks>
        /// <see cref="SharedOptionsBase.FileProvider"/> and <see cref="SharedOptionsBase.RequestPath"/> are overwritten after
        /// configure action call. In other words, setting them in configure delegate has no effect.
        /// </remarks>
        public IApplicationBuilder UseChrootStaticFiles(string rootPath,
            [StringSyntax("Route")] string requestPath,
            Action<ChrootFileProviderOptions, StaticFileOptions>? configure)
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
