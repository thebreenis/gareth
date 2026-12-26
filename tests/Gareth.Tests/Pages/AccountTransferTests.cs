using System.Net;
using Gareth.Components.Pages;
using Gareth.Services;
using Gareth.Shared;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Pages;

public sealed class AccountTransferTests : BunitContext
{
    private const long DestinationUserId = 1000001;
    private const string TrevorExport = """
        {"formatVersion":1,"sourceUserId":1000002,"playerName":"Trevor","player":{"name":"Trevor","gems":40}}
        """;

    private static readonly AccountBalanceSummary Destination = new(DestinationUserId, "New account", 0, 0)
    {
        PlayerVersion = 7,
    };

    [Fact(DisplayName = "Account transfer should preview the source and destination before importing a player")]
    public void Test1()
    {
        Given("the destination account already belongs to a device");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient());
        var cut = Render<AccountTransfer>(parameters => parameters.Add(page => page.Account, Destination));

        When("I choose Trevor's export on the destination account");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(TrevorExport, "trevor.json"));

        Then("I expect to see both identities and an import button that needs an explicit destination ID");
        cut.Find("#account-export-link").GetAttribute("href").Should().Be("/accounts/1000001/export");
        cut.Find(".account-transfer-preview").TextContent.Should().Contain("Trevor · User ID 1000002")
            .And.Contain("New account · User ID 1000001")
            .And.Contain("replace the destination's current game progress");
        cut.Find("#player-import-button").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact(DisplayName = "Account transfer should require confirmation and send a guarded import")]
    public void Test2()
    {
        Given("Trevor's export is previewed on a new destination account");
        AccountPlayerImportRequest? sent = null;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            ImportPlayer = (_, request) =>
            {
                sent = request;
                return Task.FromResult(new AccountPlayerImportSummary(DestinationUserId, "Trevor", 8));
            },
        });
        var cut = Render<AccountTransfer>(parameters => parameters.Add(page => page.Account, Destination));
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(TrevorExport, "trevor.json"));
        cut.Find("#player-import-confirmation").Input("1000001");

        When("I approve the import");
        cut.Find("#player-import-button").Click();

        Then("I expect the package to be posted with the target's current version as a guard");
        sent.Should().NotBeNull();
        sent!.ExpectedTargetVersion.Should().Be(7);
        sent.Package!.SourceUserId.Should().Be(1000002);
        cut.Find("[role=status]").TextContent.Should().Contain("Imported Trevor into User ID 1000001");
    }

    [Fact(DisplayName = "Account transfer should refuse a file that is not a player export")]
    public void Test3()
    {
        Given("the destination account is shown");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient());
        var cut = Render<AccountTransfer>(parameters => parameters.Add(page => page.Account, Destination));

        When("I choose unrelated JSON");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("{}", "other.json"));

        Then("I expect an error and no import confirmation form");
        cut.Find("[role=alert]").TextContent.Should().Contain("Choose a Gareth player export");
        cut.FindAll("#player-import-button").Should().BeEmpty();
    }

    [Fact(DisplayName = "Account transfer should clear confirmation after a stale target conflict")]
    public void Test4()
    {
        Given("the destination account changes before import is saved");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            ImportPlayer = (_, _) => throw new HttpRequestException("Changed", null, HttpStatusCode.Conflict),
        });
        var cut = Render<AccountTransfer>(parameters => parameters.Add(page => page.Account, Destination));
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(TrevorExport, "trevor.json"));
        cut.Find("#player-import-confirmation").Input("1000001");

        When("I try to import from the stale page");
        cut.Find("#player-import-button").Click();

        Then("I expect to review and confirm again");
        cut.Find("[role=alert]").TextContent.Should().Contain("changed since this page loaded");
        cut.Find("#player-import-button").HasAttribute("disabled").Should().BeTrue();
    }
}
