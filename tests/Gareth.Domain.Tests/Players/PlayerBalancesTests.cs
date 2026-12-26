using Gareth.Domain.Inventories;
using Gareth.Domain.Players;
using Gareth.Domain.SharedKernel;

namespace Gareth.Domain.Tests.Players;

public sealed class PlayerBalancesTests
{
    [Fact(DisplayName = "A player should set Gil and free crystals to absolute amounts without a gem spend")]
    public void Test1()
    {
        Given("an enrolled player with 123 Gil");
        var player = Player.Enroll(AccountNumber.From(1), Defaults.RegisteredAt);
        player.SetGil(123);

        When("I set free crystals");
        player.SetFreeCrystals(456);

        Then("I expect those balances and no spend history");
        player.Points.Of(Balances.LucrePointId).Quantity.Should().Be(123);
        player.Gems.Should().Be(456);
        player.GemSpends.Should().BeEmpty();
    }

    [Fact(DisplayName = "A player should remove Gil from stored points when it is set to zero")]
    public void Test2()
    {
        Given("a player with Gil");
        var player = Player.Enroll(AccountNumber.From(1), Defaults.RegisteredAt);
        player.SetGil(123);

        When("I set Gil to zero");
        player.SetGil(0);

        Then("I expect no Gil point in storage");
        player.Points.Of(Balances.LucrePointId).Quantity.Should().Be(0);
        player.Points.All.Should().BeEmpty();
    }

    [Theory(DisplayName = "A player should reject a Gil balance that is ")]
    [InlineData("negative", -1)]
    [InlineData("above the limit", 1_000_000_000)]
    public void Test3(string _, int amount)
    {
        Given("an enrolled player");
        var player = Player.Enroll(AccountNumber.From(1), Defaults.RegisteredAt);

        When("I set Gil out of range");
        var set = () => player.SetGil(amount);

        Then("I expect an argument error and no balance change");
        set.Should().Throw<ArgumentOutOfRangeException>();
        player.Points.All.Should().BeEmpty();
    }

    [Theory(DisplayName = "A player should reject a crystal balance that is ")]
    [InlineData("negative", -1)]
    [InlineData("above the limit", 1_000_000_000)]
    public void Test4(string _, int amount)
    {
        Given("an enrolled player");
        var player = Player.Enroll(AccountNumber.From(1), Defaults.RegisteredAt);

        When("I set free crystals out of range");
        var set = () => player.SetFreeCrystals(amount);

        Then("I expect an argument error and no balance change");
        set.Should().Throw<ArgumentOutOfRangeException>();
        player.Gems.Should().Be(0);
    }
}
