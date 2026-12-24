using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Media.Imaging;
using Orak.Modules.Media.Services;
using Orak.Modules.Media.Storage;

namespace Orak.Modules.Media;

public static class MediaModuleRegistration
{
    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(MediaModuleRegistration).Assembly;

    public static IServiceCollection AddMediaModule(this IServiceCollection services)
    {
        services.AddScoped<IFileStorage, LocalDiskFileStorage>();
        services.AddSingleton<ImageProcessor>();
        services.AddSingleton<UploadRateLimit>();
        services.AddScoped<MediaService>();
        services.AddScoped<IMediaService>(services => services.GetRequiredService<MediaService>());
        services.AddScoped<IPrivateImages, PrivateImages>();
        services.AddScoped<IMediaReader, MediaReader>();
        services.AddScoped<IMediaLibrary, MediaLibrary>();
        services.AddScoped<IAppIconPainter, AppIconPainter>();
        services.AddScoped<IMediaUsageWriter, MediaUsageWriter>();
        services.AddSingleton<MediaCleanup>();
        return services;
    }
}
