using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class OriginVerificationTests(ApiFactory api)
{
    [Fact]
    public async Task Only_requests_that_came_through_CloudFront_are_accepted()
    {
        using var behindCloudFront = api.WithWebHostBuilder(builder => builder.UseSetting("OriginVerify", "the-secret"));
        var client = behindCloudFront.CreateClient();

        (await client.GetAsync("/api/v1/products")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK, "Elastic Beanstalk calls it directly");

        client.DefaultRequestHeaders.Add("X-Origin-Verify", "the-secret");
        (await client.GetAsync("/api/v1/products")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
