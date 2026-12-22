using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Soenneker.Utils.Paths.Resources.Abstract;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Soenneker.Validators.ZipCode.Exists.Abstract;
using Soenneker.Tests.HostedUnit;


namespace Soenneker.Validators.ZipCode.Exists.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class ZipCodeExistsValidatorTests : HostedUnitTest
{
    private readonly IZipCodeExistsValidator _validator;

    public ZipCodeExistsValidatorTests(Host host) : base(host)
    {
        _validator = Resolve<IZipCodeExistsValidator>(true);
    }

    [Test]
    public async ValueTask Matches_the_packaged_snapshot_for_every_five_digit_code(CancellationToken cancellationToken)
    {
        var paths = Resolve<IResourcesPathUtil>(true);
        string path = await paths.GetResourceFilePath("zipcodes.txt", cancellationToken);
        var codes = new HashSet<string>(await File.ReadAllLinesAsync(path, cancellationToken));

        for (int i = 0; i < 100000; i++)
        {
            string code = i.ToString("D5", CultureInfo.InvariantCulture);
            bool found = await _validator.Validate(code, cancellationToken);
            if (found != codes.Contains(code))
                throw new System.InvalidOperationException($"ZIP code lookup disagreed with the snapshot for {code}");
        }
    }

    [Test]
    [Arguments("611")]
    [Arguments("0611")]
    [Arguments(" 0611")]
    [Arguments("0061x")]
    [Arguments("\uFF10\uFF10\uFF16\uFF11\uFF11")]
    public async ValueTask Rejects_non_ascii_or_incomplete_codes(string code, CancellationToken cancellationToken)
    {
        (await _validator.Validate(code, cancellationToken)).Should().BeFalse();
    }

    [Test]
    public async ValueTask Validate_ValidZipCode_ReturnsTrue(CancellationToken cancellationToken)
    {
        const string validZipCode = "00611";
        bool result = await _validator.Validate(validZipCode, cancellationToken);

        result.Should().BeTrue();
    }

    [Test]
    public async ValueTask Validate_LongZipCode_ReturnsTrue(CancellationToken cancellationToken)
    {
        const string longZipCode = "00611-5353";
        bool result = await _validator.Validate(longZipCode, cancellationToken);

        result.Should().BeTrue();
    }

    [Test]
    public async ValueTask Validate_InvalidZipCode_ReturnsFalse(CancellationToken cancellationToken)
    {
        const string validZipCode = "12345";
        bool result = await _validator.Validate(validZipCode, cancellationToken);

        result.Should().BeFalse();
    }
}
