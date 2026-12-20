using ScuroGuardiano.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal sealed class ReadonlyOptions
{
    public ReadonlyOptions(ChrootFileProviderOptions options)
    {
        options.Validate();

        RetriesOnEgain = options.RetriesOnEagain;
        DelayBetweenRetries = options.DelayBetweenRetries;
        ReturnNotFoundAfterFailedEgainRetries = options.ReturnNotFoundAfterFailedEagainRetries;
        Strategy = options.Strategy;
        DisallowCrossMounts = options.DisallowCrossMounts;
        ResolveNoSymlinks = options.ResolveNoSymlinks;
        AllowSymlinkForRootDirectory = options.AllowSymlinkForRootDirectory;
        MaxDirectoryUpSegments = options.MaxDirectoryUpSegments;
        ExcludeDotPrefixed = options.ExcludeDotPrefixed;
    }

    public int RetriesOnEgain { get; }
    public TimeSpan DelayBetweenRetries { get;}
    public bool ReturnNotFoundAfterFailedEgainRetries { get; }
    public ChrootRootDirectoryStrategy Strategy { get; }
    public bool DisallowCrossMounts { get; }
    public bool ResolveNoSymlinks { get; }
    public bool AllowSymlinkForRootDirectory { get; }
    public int MaxDirectoryUpSegments { get; }
    public bool ExcludeDotPrefixed { get; }

    public static readonly ReadonlyOptions Default = new(new ChrootFileProviderOptions());

}
