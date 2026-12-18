using System.Net;
using BankAssist.Application.Applications;
using BankAssist.Application.Kyc;
using BankAssist.Domain.Enums;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class KycTests(ApiFactory api)
{
    public static TheoryData<string, byte[], HttpStatusCode> Files() => new()
    {
        { "a.pdf", ApiExtensions.Pdf, HttpStatusCode.OK },
        { "a.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0], HttpStatusCode.OK },
        { "a.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0], HttpStatusCode.OK },
        { "program-renamed.pdf", "MZ\u0090\0 this is an exe"u8.ToArray(), HttpStatusCode.BadRequest },
        { "page.pdf", "<html><script>alert(1)</script>"u8.ToArray(), HttpStatusCode.BadRequest },
        { "empty.pdf", [], HttpStatusCode.BadRequest },
        { "too-big.pdf", [.. ApiExtensions.Pdf, .. new byte[KycService.MaxFileSize]], HttpStatusCode.BadRequest }
    };

    [Theory, MemberData(nameof(Files))]
    public async Task Files_are_judged_by_content_and_size_not_by_name(string name, byte[] content, HttpStatusCode expected)
    {
        var customer = await api.CustomerAsync();
        var application = await customer.ApplyAsync();
        (await customer.UploadAsync(application.Id, KycDocumentType.Pan, content, name)).StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task A_document_downloads_through_a_link_that_expires()
    {
        var customer = await api.CustomerAsync();
        var application = await customer.ApplyAsync();
        var document = await (await customer.UploadAsync(application.Id, KycDocumentType.Pan)).ReadAsync<KycDocumentDto>();

        var link = await customer.GetAsync<DownloadLinkDto>($"/api/v1/applications/{application.Id}/documents/{document.Id}/download-link");

        link.ExpiresAt.Should().BeCloseTo(api.Time.GetUtcNow().UtcDateTime.AddMinutes(5), TimeSpan.FromSeconds(1));
        var path = link.Url.StartsWith('/') ? link.Url : new Uri(link.Url).PathAndQuery;
        (await api.Anonymous().GetByteArrayAsync(path)).Should().Equal(ApiExtensions.Pdf);
        (await api.Anonymous().GetAsync(path[..^4] + "AAAA")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_rejected_document_can_be_uploaded_again()
    {
        var customer = await api.CustomerAsync();
        var agent = await api.AgentAsync();
        var application = await customer.ApplyAsync();
        var document = await (await customer.UploadAsync(application.Id, KycDocumentType.Pan)).ReadAsync<KycDocumentDto>();
        await agent.MoveAsync(application.Id, ApplicationStatus.UnderReview);
        (await agent.SendJsonAsync($"/api/v1/applications/{application.Id}/documents/{document.Id}/review", new ReviewDocumentRequest(false, "Blurry")))
            .EnsureSuccessStatusCode();

        (await customer.UploadAsync(application.Id, KycDocumentType.Pan)).EnsureSuccessStatusCode();

        var detail = await customer.GetAsync<ApplicationDetailDto>($"/api/v1/applications/{application.Id}");
        detail.Documents.Should().ContainSingle().Which.Status.Should().Be(VerificationStatus.Pending);
    }
}
