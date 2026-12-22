using System;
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

public sealed class ZipCodeExistsValidator : Validator.Validator, IZipCodeExistsValidator
{
    private readonly AsyncSingleton<ZipCodeIndex> _zipCodes;
    private readonly IFileUtil _fileUtil;
    private readonly IResourcesPathUtil _resourcesPathUtil;

    public ZipCodeExistsValidator(ILogger<ZipCodeExistsValidator> logger, IFileUtil fileUtil, IResourcesPathUtil resourcesPathUtil) : base(logger)
    {
        _fileUtil = fileUtil;
        _resourcesPathUtil = resourcesPathUtil;
        _zipCodes = new AsyncSingleton<ZipCodeIndex>(this,
            static (state, token) => ((ZipCodeExistsValidator)state).CreateIndex(token));
    }

    private async ValueTask<ZipCodeIndex> CreateIndex(CancellationToken token)
    {
        string path = await _resourcesPathUtil.GetResourceFilePath("zipcodes.txt", token).NoSync();

        return await ZipCodeIndex.Load(_fileUtil, path, token).NoSync();
    }

    public async ValueTask<bool> Validate(string zipCode, CancellationToken cancellationToken = default)
    {
        if (zipCode.IsNullOrWhiteSpace())
            return false;

        if (zipCode.Length > 5 && Logger.IsEnabled(LogLevel.Warning))
        {
            Logger.LogWarning("ZipCodes longer than 5 are not supported and are trimmed past 5 characters");
        }

        ZipCodeIndex zipCodes = await _zipCodes.Get(cancellationToken).NoSync();
        return zipCodes.Contains(zipCode);
    }

    public ValueTask DisposeAsync()
    {
        return _zipCodes.DisposeAsync();
    }

    public void Dispose()
    {
        _zipCodes.Dispose();
    }
}
