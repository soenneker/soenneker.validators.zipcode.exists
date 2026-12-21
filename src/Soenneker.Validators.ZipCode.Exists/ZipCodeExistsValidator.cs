using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Soenneker.Extensions.String;
using Soenneker.Extensions.ValueTask;
using Soenneker.Utils.AsyncSingleton;
using Soenneker.Utils.File.Abstract;
using Soenneker.Utils.Paths.Resources.Abstract;
using Soenneker.Validators.ZipCode.Exists.Abstract;

namespace Soenneker.Validators.ZipCode.Exists;

/// <inheritdoc cref="IZipCodeExistsValidator" />
public sealed class ZipCodeExistsValidator : Validator.Validator, IZipCodeExistsValidator
{
    private readonly AsyncSingleton<HashSet<string>> _zipCodesSet;
    private readonly IFileUtil _fileUtil;
    private readonly IResourcesPathUtil _resourcesPathUtil;

    public ZipCodeExistsValidator(ILogger<ZipCodeExistsValidator> logger, IFileUtil fileUtil, IResourcesPathUtil resourcesPathUtil) : base(logger)
    {
        _fileUtil = fileUtil;
        _resourcesPathUtil = resourcesPathUtil;
        _zipCodesSet = new AsyncSingleton<HashSet<string>>(this,
            static (state, token) => ((ZipCodeExistsValidator)state).CreateZipCodesSet(token));
    }

    private async ValueTask<HashSet<string>> CreateZipCodesSet(CancellationToken token)
    {
        string path = await _resourcesPathUtil.GetResourceFilePath("zipcodes.txt", token).NoSync();

        return await _fileUtil.ReadToHashSet(path, StringComparer.OrdinalIgnoreCase, cancellationToken: token)
            .NoSync();
    }

    public async ValueTask<bool> Validate(string zipCode, CancellationToken cancellationToken = default)
    {
        if (zipCode.IsNullOrWhiteSpace())
            return false;

        if (zipCode.Length > 5 && Logger.IsEnabled(LogLevel.Warning))
        {
            Logger.LogWarning("ZipCodes longer than 5 are not supported and are trimmed past 5 characters");
        }

        HashSet<string> zipCodes = await _zipCodesSet.Get(cancellationToken).NoSync();
        if (zipCode.Length <= 5)
            return zipCodes.Contains(zipCode);

        if (zipCodes.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup))
            return lookup.Contains(zipCode.AsSpan(0, 5));

        return zipCodes.Contains(zipCode[..5]);
    }

    public ValueTask DisposeAsync()
    {
        return _zipCodesSet.DisposeAsync();
    }

    public void Dispose()
    {
        _zipCodesSet.Dispose();
    }
}
