using System.Reflection;
using System.Text.Json;
using Gareth.Domain.Providers;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.MasterData;
using Gareth.Shared.MasterData;

namespace Gareth.Api.Tests.Unit.Providers;

public sealed class MasterDataProviderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"gareth-master-{Guid.NewGuid():N}");

    public MasterDataProviderTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact(DisplayName = "Master data provider should read a quest chapter's episode, stamina, rewards and reward groups")]
    public void Test1()
    {
        Given("a quest chapter table with two chapters and fields the provider ignores");
        WriteTable("MasterQuestChapter", """
            [
              {"ReleaseLabel":"release.initial","MasterQuestChapterId":11,"MasterQuestEpisodeId":1,"ConsumeStamina":7,"RewardUserExp":8,"RewardUnitExp":21,"RewardGold":700,"FirstClearMasterRewardGroupId":40,"ClearMasterRewardGroupId":30,"MasterQuestMissionGroupId":1010,"MasterQuestTimeRankId":280002000001},
              {"MasterQuestChapterId":12,"MasterQuestEpisodeId":1}
            ]
            """);

        When("I get the first chapter");
        var chapter = CreateProvider().GetQuestChapter(11);

        Then("I expect every field the server uses");
        chapter.Should().Be(new QuestChapterMasterInfo(11, 1, 7, 8, 21, 700, 40, 30, 1010, 280002000001));
    }

    [Fact(DisplayName = "Master data provider should return a chapter with no episode, cost or rewards when the chapter is unknown")]
    public void Test2()
    {
        Given("an empty quest chapter table");
        WriteTable("MasterQuestChapter", "[]");

        When("I get a chapter that is not in it");
        var chapter = CreateProvider().GetQuestChapter(99);

        Then("I expect an empty chapter with the requested id");
        chapter.Should().Be(new QuestChapterMasterInfo(99, 0, 0, 0, 0, 0, 0, 0, 0, 0));
    }

    [Fact(DisplayName = "Master data provider should read a character's rarity and weapon, and default an unknown character to rarity three with no weapon")]
    public void Test3()
    {
        Given("a character table with one character");
        WriteTable("MasterCharacter", """[{"MasterCharacterId":600210305001,"Rarity":4,"MasterWeaponId":3201000021}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the stored character for the known one and the default for an unknown one");
        var known = provider.GetCharacter(600210305001);
        var unknown = provider.GetCharacter(600299999001);
        known.Should().Be(new CharacterMasterInfo(600210305001, 4, 3201000021));
        unknown.Should().Be(new CharacterMasterInfo(600299999001, 3, 0));
    }

    [Fact(DisplayName = "Master data provider should find a lottery by id and return null for an unknown lottery")]
    public void Test4()
    {
        Given("a lottery table with one lottery");
        WriteTable("MasterLottery", """[{"MasterLotteryId":6002000101,"MasterLotteryShopId":6001000001,"MasterLotteryRateGroupId":2,"ReplaceRateGroupStep":"","ReplaceRateGroupStepId":"","RewardCount":1,"GemCost":300,"TicketCost":1,"LimitDrawCount":1,"ConsumeItemId":1080002,"Point":1}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the stored lottery for the known one and null for an unknown one");
        var known = provider.FindLottery(6002000101);
        var unknown = provider.FindLottery(123);
        known.Should().Be(new LotteryMasterInfo(6002000101, 6001000001, 2, 1, 300, 1, 1, 1080002, 1, 0, 0));
        unknown.Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should group lottery rates and rewards by their group id, in table order")]
    public void Test5()
    {
        Given("rate and reward tables with two groups each");
        WriteTable("MasterLotteryRate", """
            [
              {"MasterLotteryRateGroupId":2,"MasterLotteryRewardGroupId":7,"Rate":9000},
              {"MasterLotteryRateGroupId":3,"MasterLotteryRewardGroupId":8,"Rate":10000},
              {"MasterLotteryRateGroupId":2,"MasterLotteryRewardGroupId":9,"Rate":1000}
            ]
            """);
        WriteTable("MasterLotteryReward", """
            [
              {"MasterLotteryRewardId":1,"MasterLotteryRewardGroupId":7,"LotteryRewardType":3,"LotteryRewardId":600210201001},
              {"MasterLotteryRewardId":2,"MasterLotteryRewardGroupId":8,"LotteryRewardType":2,"LotteryRewardId":5},
              {"MasterLotteryRewardId":3,"MasterLotteryRewardGroupId":7,"LotteryRewardType":3,"LotteryRewardId":600210202001}
            ]
            """);

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect only the rows of rate group two and reward group seven when I get them");
        var rateGroups = provider.RateGroupsOf(2);
        var rewards = provider.RewardsOf(7);
        rateGroups.Should().Equal(new LotteryRateGroup(7, 9000), new LotteryRateGroup(9, 1000));
        rewards.Should().Equal(
            new LotteryRewardMasterInfo(1, 3, 600210201001),
            new LotteryRewardMasterInfo(3, 3, 600210202001));
    }

    [Fact(DisplayName = "Master data provider should group quest rewards by group and find any reward by its own id")]
    public void Test6()
    {
        Given("a reward table with rows in two groups");
        WriteTable("MasterReward", """
            [
              {"MasterRewardId":411300200001,"MasterRewardGroupId":420013002000,"RewardType":6,"RewardItemId":520001002000,"Quantity":1},
              {"MasterRewardId":411400000101,"MasterRewardGroupId":420014000001,"RewardType":1,"RewardItemId":0,"Quantity":10}
            ]
            """);

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect a group's row, and a reward from the other group found by its id");
        var group = provider.QuestRewardsOf(420013002000);
        var found = provider.FindReward(411400000101);
        group.Should().Equal(new QuestRewardMasterInfo(411300200001, 420013002000, (RewardType)6, 520001002000, 1));
        found.Should().Be(new QuestRewardMasterInfo(411400000101, 420014000001, (RewardType)1, 0, 10));
    }

    [Fact(DisplayName = "Master data provider should group lottery equipment rows by their equipment group, keeping each row's draw group")]
    public void Test7()
    {
        Given("a lottery equipment table with two equipment groups");
        WriteTable("MasterLotteryEquipment", """
            [
              {"MasterLotteryEquipmentId":1,"MasterLotteryEquipmentGroupId":520001002000,"Group":1,"LotteryEquipmentType":1,"MasterRewardId":411100003801,"Rate":10000},
              {"MasterLotteryEquipmentId":2,"MasterLotteryEquipmentGroupId":520001002000,"Group":2,"LotteryEquipmentType":2,"MasterLotteryEquipmentSeriesGroupId":540000000001,"Rarity":3,"IsHead":true,"IsRing":true,"MasterRewardId":0,"Rate":500},
              {"MasterLotteryEquipmentId":3,"MasterLotteryEquipmentGroupId":520001002001,"Group":1,"LotteryEquipmentType":1,"MasterRewardId":5,"Rate":1}
            ]
            """);

        When("I get the first equipment group");
        var rows = CreateProvider().LotteryEquipmentsOf(520001002000);

        Then("I expect both of its rows");
        rows.Should().Equal(
            new LotteryEquipmentMasterInfo(1, 1, 1, 0, 0, EquipmentTypes.None, 411100003801, 10000),
            new LotteryEquipmentMasterInfo(2, 2, 2, 540000000001, 3, EquipmentTypes.Head | EquipmentTypes.Ring, 0, 500));
    }

    [Theory(DisplayName = "Master data provider should read the kinds of equipment a row allows when it is marked ")]
    [InlineData("IsAll", EquipmentTypes.All)]
    [InlineData("IsHead", EquipmentTypes.Head)]
    [InlineData("IsBody", EquipmentTypes.Body)]
    [InlineData("IsArm", EquipmentTypes.Arm)]
    [InlineData("IsNecklace", EquipmentTypes.Necklace)]
    [InlineData("IsRing", EquipmentTypes.Ring)]
    [InlineData("IsSpecial", EquipmentTypes.Special)]
    public void Test8(string mark, EquipmentTypes expected)
    {
        Given("a lottery equipment row with that mark");
        WriteTable("MasterLotteryEquipment", $$"""[{"MasterLotteryEquipmentId":1,"MasterLotteryEquipmentGroupId":5,"{{mark}}":true}]""");

        When("I get the row");
        var row = CreateProvider().LotteryEquipmentsOf(5).Single();

        Then("I expect those kinds");
        row.AllowedTypes.Should().Be(expected);
    }

    [Fact(DisplayName = "Master data provider should find the equipment of every series in a lottery's series group")]
    public void Test9()
    {
        Given("a group of two series, one of which has no equipment, and a series outside it");
        WriteTable("MasterLotteryEquipmentSeries", """
            [
              {"MasterLotteryEquipmentSeriesGroupId":540,"MasterEquipmentSeriesId":1},
              {"MasterLotteryEquipmentSeriesGroupId":540,"MasterEquipmentSeriesId":2},
              {"MasterLotteryEquipmentSeriesGroupId":541,"MasterEquipmentSeriesId":3}
            ]
            """);
        WriteTable("MasterEquipment", """
            [
              {"MasterEquipmentId":11,"MasterEquipmentSeriesId":1,"EquipmentType":1},
              {"MasterEquipmentId":12,"MasterEquipmentSeriesId":1,"EquipmentType":2},
              {"MasterEquipmentId":31,"MasterEquipmentSeriesId":3,"EquipmentType":1}
            ]
            """);

        When("I get the group's equipment");
        var equipments = CreateProvider().EquipmentsOf(540);

        Then("I expect the first series' pieces");
        equipments.Should().Equal(
            new EquipmentMasterInfo(11, 1) { MasterEquipmentSeriesId = 1 },
            new EquipmentMasterInfo(12, 2) { MasterEquipmentSeriesId = 1 });
    }

    [Fact(DisplayName = "Master data provider should group main options by kind of equipment, and sub options and their rates by rarity")]
    public void Test10()
    {
        Given("the three tables");
        WriteTable("MasterEquipmentMainOption", """[{"MasterEquipmentMainOptionId":3004010101,"EquipmentType":1,"EfficacyType":4,"EfficacyValueType":2,"EnableDuplicatedWithSubOption":true}]""");
        WriteTable("MasterEquipmentSubOption", """[{"MasterEquipmentSubOptionId":3006010101,"Rarity":1,"EfficacyType":5,"EfficacyValueType":1,"MinValue":19,"MaxValue":26}]""");
        WriteTable("MasterEquipmentSubOptionRate", """[{"MasterEquipmentSubOptionRateId":3007000100,"Rarity":1,"OpenCount":2,"Rate":5000}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each row under its key");
        provider.EquipmentMainOptionsOf(1).Should().Equal(new EquipmentMainOptionMasterInfo(3004010101, 4, 2, true));
        provider.EquipmentSubOptionsOf(1).Should().Equal(new EquipmentSubOptionMasterInfo(3006010101, 5, 1, 19, 26));
        provider.EquipmentSubOptionRatesOf(1).Should().Equal(new EquipmentSubOptionRateMasterInfo(2, 5000));
    }

    [Fact(DisplayName = "Master data provider should find the rewards of a tutorial, and none when it gives none")]
    public void Test11()
    {
        Given("a tutorial with a reward and one without");
        WriteTable("MasterTutorial", """[{"MasterTutorialId":1,"MasterRewardGroupId":42},{"MasterTutorialId":2,"MasterRewardGroupId":0}]""");
        WriteTable("MasterReward", """[{"MasterRewardId":5,"MasterRewardGroupId":42,"RewardType":2,"RewardItemId":1050001,"Quantity":36}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the reward for the first tutorial only");
        provider.TutorialRewardsOf(1).Should().Equal(new QuestRewardMasterInfo(5, 42, (RewardType)2, 1050001, 36));
        provider.TutorialRewardsOf(2).Should().BeEmpty();
        provider.TutorialRewardsOf(3).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should find the mana board panels of a character with the crystals of its element, and none when the character has no board")]
    public void Test12()
    {
        Given("two characters of different elements on one board, one character without a board, and a panel listing the common placeholders");
        WriteTable("MasterCharacter", """[{"MasterCharacterId":600211101001,"MasterManaBoardId":71000051010,"Attribute":6},{"MasterCharacterId":600210305001,"MasterManaBoardId":71000051010,"Attribute":5},{"MasterCharacterId":2,"MasterManaBoardId":0}]""");
        WriteTable("MasterManaBoard", """[{"MasterManaBoardId":71000051010,"MasterManaBoardPanelGroupId":5110}]""");
        WriteTable("MasterManaBoardPanel", """[{"MasterManaBoardPanelId":72051101101,"MasterManaBoardPanelGroupId":5110,"RequiredRarity":1,"RequiredLevel":20,"StatusType":1,"SortOrder":1,"RequiredItemId1":1044001,"RequiredItemAmount1":9,"RequiredItemId2":1044002,"RequiredItemAmount2":2,"RequiredItemId3":1044003,"RequiredItemAmount3":3,"RequiredItemId4":0,"RequiredItemAmount4":1}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each character's own element crystals, the common material for the fourth slot, and nothing for the character without a board");
        provider.ManaBoardPanelsOf(600211101001).Should().BeEquivalentTo(
            [new ManaBoardPanelMasterInfo(72051101101, 1, 20, 1, 1, [new(1046001, 9), new(1046002, 2), new(1046003, 3), new(1049000, 1)])]);
        provider.ManaBoardPanelsOf(600210305001).Should().BeEquivalentTo(
            [new ManaBoardPanelMasterInfo(72051101101, 1, 20, 1, 1, [new(1045001, 9), new(1045002, 2), new(1045003, 3), new(1049000, 1)])]);
        provider.ManaBoardPanelsOf(2).Should().BeEmpty();
        provider.ManaBoardPanelsOf(3).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should find the treasure chests of a quest, and none when it has none")]
    public void Test13()
    {
        Given("a quest with two treasure chests");
        WriteTable("MasterTreasureChest", """[{"MasterTreasureChestId":261000110501,"MasterQuestChapterId":210010001105,"MasterRewardGroupId":7},{"MasterTreasureChestId":261000110502,"MasterQuestChapterId":210010001105,"MasterRewardGroupId":8}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the two for that quest only");
        provider.TreasureChestsOf(210010001105).Should().Equal(
            new TreasureChestMasterInfo(261000110501, 7), new TreasureChestMasterInfo(261000110502, 8));
        provider.TreasureChestsOf(210010001106).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should group enemy drops by their drop group in table order, and find a drop by its own id")]
    public void Test14()
    {
        Given("two drops of one group and one of another");
        WriteTable("MasterQuestDrop", """[{"ReleaseLabel":"","MasterQuestDropId":2017000101,"MasterQuestDropGroupId":2017000,"Group":1,"Rate":2000,"MasterRewardGroupId":41},{"ReleaseLabel":"","MasterQuestDropId":2017002001,"MasterQuestDropGroupId":2017002,"Group":1,"Rate":10000,"MasterRewardGroupId":43},{"ReleaseLabel":"","MasterQuestDropId":2017000201,"MasterQuestDropGroupId":2017000,"Group":2,"Rate":500,"MasterRewardGroupId":42}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each group's drops in table order, each drop by its id, and nothing for an unknown group or id");
        provider.QuestDropsOf(2017000).Should().Equal(
            new QuestDropMasterInfo(2017000101, 2017000, 1, 2000, 41), new QuestDropMasterInfo(2017000201, 2017000, 2, 500, 42));
        provider.QuestDropsOf(2017002).Should().Equal(new QuestDropMasterInfo(2017002001, 2017002, 1, 10000, 43));
        provider.FindQuestDrop(2017000201).Should().Be(new QuestDropMasterInfo(2017000201, 2017000, 2, 500, 42));
        provider.QuestDropsOf(2017001).Should().BeEmpty();
        provider.FindQuestDrop(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should list a login bonus's days in day order, and none for an unknown bonus")]
    public void Test15()
    {
        Given("two days of the beginner bonus, out of order, and a day of another bonus");
        WriteTable("MasterLoginBonusContent", """[{"ReleaseLabel":"release.initial","MasterLoginBonusContentId":52020001002,"MasterLoginBonusId":51000020001,"Day":2,"MasterRewardGroupId":420051000007},{"ReleaseLabel":"release.initial","MasterLoginBonusContentId":52000001001,"MasterLoginBonusId":51000000001,"Day":1,"MasterRewardGroupId":420051000002},{"ReleaseLabel":"release.initial","MasterLoginBonusContentId":52020001001,"MasterLoginBonusId":51000020001,"Day":1,"MasterRewardGroupId":420051000006}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the beginner bonus's two days in order, and nothing for an unknown bonus");
        provider.LoginBonusContentsOf(51000020001).Should().Equal(
            new LoginBonusContentMasterInfo(51000020001, 1, 420051000006), new LoginBonusContentMasterInfo(51000020001, 2, 420051000007));
        provider.LoginBonusContentsOf(51000099999).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should read a ten-draw lottery's points and its guaranteed last slot")]
    public void Test16()
    {
        Given("a ten-draw lottery whose tenth result comes from rate group 5");
        WriteTable("MasterLottery", """[{"MasterLotteryId":6002200102,"MasterLotteryShopId":6001002001,"MasterLotteryRateGroupId":1,"ReplaceRateGroupStep":"10","ReplaceRateGroupStepId":"5","RewardCount":10,"ConsumeType":1,"ConsumeItemId":0,"GemCost":2700,"TicketCost":0,"LimitDrawCount":0,"Point":10}]""");

        When("I find the lottery");
        var lottery = CreateProvider().FindLottery(6002200102);

        Then("I expect its ten points and the tenth slot's rate group");
        lottery.Should().Be(new LotteryMasterInfo(6002200102, 6001002001, 1, 10, 2700, 0, 0, 0, 10, 10, 5));
    }

    [Fact(DisplayName = "Master data provider should list a lottery's steps in step order, and none for a lottery without steps")]
    public void Test17()
    {
        Given("two steps of one lottery, out of order, and a step of another lottery");
        WriteTable("MasterLotteryStep", """[{"ReleaseLabel":"x","MasterLotteryStepId":6005000102,"MasterLotteryId":6002200412,"Step":2,"NextStep":1,"MasterLotteryRateGroupId":153,"ReplaceRateGroupStep":"","ReplaceRateGroupStepId":"","RewardCount":10,"GemCost":2700,"TicketCost":0,"Point":0},{"ReleaseLabel":"x","MasterLotteryStepId":6005004101,"MasterLotteryId":6002200412,"Step":1,"NextStep":0,"MasterLotteryRateGroupId":153,"ReplaceRateGroupStep":"10","ReplaceRateGroupStepId":"164","RewardCount":10,"GemCost":1350,"TicketCost":0,"Point":0},{"ReleaseLabel":"x","MasterLotteryStepId":6005004201,"MasterLotteryId":6002200422,"Step":1,"NextStep":0,"MasterLotteryRateGroupId":204,"ReplaceRateGroupStep":"10","ReplaceRateGroupStepId":"216","RewardCount":10,"GemCost":1350,"TicketCost":0,"Point":0}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the lottery's two steps in order, and nothing for a lottery without steps");
        provider.LotteryStepsOf(6002200412).Should().Equal(
            new LotteryStepMasterInfo(6002200412, 1, 0, 153, 10, 164, 10, 1350, 0, 0),
            new LotteryStepMasterInfo(6002200412, 2, 1, 153, 0, 0, 10, 2700, 0, 0));
        provider.LotteryStepsOf(6002200102).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should find a banner's trade point item by its shop, and null for a banner without one")]
    public void Test18()
    {
        Given("the trade point item of one banner");
        WriteTable("MasterLotteryPointItem", """[{"ReleaseLabel":"x","MasterLotteryPointItemId":6007002039,"MasterLotteryShopId":6001020391,"ItemCategory":9,"MaxLimit":10000,"AutoExchangeRate":1,"AutoExchangeMasterRewardGroupId":420034000023,"AutoExchangeReleaseLabel":"y"}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the banner's item, its limit and its exchange never opening for a release the data lacks, and null for another banner");
        provider.FindLotteryPointItem(6001020391).Should().Be(
            new LotteryPointItemMasterInfo(6007002039, 6001020391, 10000, 1, 420034000023, ReleaseWindow.Never)
            {
                ReleaseLabel = "x",
                Release = ReleaseWindow.Never,
            });
        provider.FindLotteryPointItem(6001000001).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should read the login bonuses in id order with their release windows")]
    public void Test19()
    {
        Given("an everyday bonus that always runs, a comeback bonus in local time, and a bonus whose release is missing");
        WriteTable("MasterLoginBonus", """[{"ReleaseLabel":"release.comeback","MasterLoginBonusId":51000030001,"LoginBonusTargetType":3,"DisplayPriority":1,"TargetValue":21,"Laps":1,"LogoPath":"","BackgroundImagePath":""},{"ReleaseLabel":"release.initial","MasterLoginBonusId":51000000001,"LoginBonusTargetType":0,"DisplayPriority":4,"TargetValue":0,"Laps":0,"LogoPath":"","BackgroundImagePath":""},{"ReleaseLabel":"release.gone","MasterLoginBonusId":51000020002,"LoginBonusTargetType":2,"DisplayPriority":1,"TargetValue":0,"Laps":1,"LogoPath":"","BackgroundImagePath":""}]""");
        WriteTable("MasterRelease", """[{"MasterReleaseId":301020001,"ReleaseLabel":"release.initial","OpenAt":"","CloseAt":"","IsLocal":false,"Region":15},{"MasterReleaseId":301021082,"ReleaseLabel":"release.comeback","OpenAt":"2022/07/15 4:00:00","CloseAt":"2022/09/30 3:59:59","IsLocal":true,"Region":15}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the bonuses in id order, the comeback bonus's window in local time, and the missing release never open");
        provider.LoginBonuses.Should().Equal(
            new LoginBonusMasterInfo(51000000001, 0, 0, 0, ReleaseWindow.Always),
            new LoginBonusMasterInfo(51000020002, 2, 0, 1, ReleaseWindow.Never),
            new LoginBonusMasterInfo(
                51000030001,
                3,
                21,
                1,
                new ReleaseWindow(new DateTime(2022, 7, 15, 4, 0, 0, DateTimeKind.Unspecified), new DateTime(2022, 9, 30, 3, 59, 59, DateTimeKind.Unspecified), true)));
    }

    [Fact(DisplayName = "Master data provider should list every trade point item with its start and exchange releases")]
    public void Test20()
    {
        Given("trade point items that open from 2023/01/01, with one exchanging from 2023/12/31");
        WriteTable("MasterLotteryPointItem", """[{"ReleaseLabel":"release.start","MasterLotteryPointItemId":6007002039,"MasterLotteryShopId":6001020391,"ItemCategory":9,"MaxLimit":10000,"AutoExchangeRate":1,"AutoExchangeMasterRewardGroupId":420034000023,"AutoExchangeReleaseLabel":"release.close"},{"ReleaseLabel":"release.start","MasterLotteryPointItemId":6007002001,"MasterLotteryShopId":6001020011,"ItemCategory":9,"MaxLimit":10000,"AutoExchangeRate":0,"AutoExchangeMasterRewardGroupId":0,"AutoExchangeReleaseLabel":""}]""");
        WriteTable("MasterRelease", """[{"MasterReleaseId":301060299,"ReleaseLabel":"release.start","OpenAt":"2023/01/01 6:00:00","CloseAt":"","IsLocal":false,"Region":15},{"MasterReleaseId":301060300,"ReleaseLabel":"release.close","OpenAt":"2023/12/31 6:00:00","CloseAt":"","IsLocal":false,"Region":15}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect both items in id order with their start windows, and the first without an exchange");
        provider.LotteryPointItems.Should().Equal(
            new LotteryPointItemMasterInfo(6007002001, 6001020011, 10000)
            {
                ReleaseLabel = "release.start",
                Release = new ReleaseWindow(new DateTime(2023, 1, 1, 6, 0, 0, DateTimeKind.Unspecified), null, false),
            },
            new LotteryPointItemMasterInfo(
                6007002039, 6001020391, 10000, 1, 420034000023, new ReleaseWindow(new DateTime(2023, 12, 31, 6, 0, 0, DateTimeKind.Unspecified), null, false))
            {
                ReleaseLabel = "release.start",
                Release = new ReleaseWindow(new DateTime(2023, 1, 1, 6, 0, 0, DateTimeKind.Unspecified), null, false),
            });
    }

    [Fact(DisplayName = "Master data provider should read the character levels, the tomes' exp, the serums and the serum ceilings")]
    public void Test21()
    {
        Given("two level groups, a tome, a serum, a ceiling and a character that names them");
        WriteTable("MasterCharacterLevel", """[{"MasterCharacterLevelId":610101001002,"MasterCharacterLevelGroupId":1,"Level":2,"RequiredExp":10,"Price":0},{"MasterCharacterLevelId":610101001001,"MasterCharacterLevelGroupId":1,"Level":1,"RequiredExp":0,"Price":0},{"MasterCharacterLevelId":610101002001,"MasterCharacterLevelGroupId":2,"Level":1,"RequiredExp":0,"Price":0}]""");
        WriteTable("MasterCharacterExpItem", """[{"MasterCharacterExpItemId":1020002,"Value":50,"Price":60}]""");
        WriteTable("MasterStatusWaterItem", """[{"MasterStatusWaterItemId":1120003,"ItemCategory":12,"StatusType":3,"Value":5,"MaxLimit":99999,"Price":0}]""");
        WriteTable("MasterCharacterStatusWaterLimit", """[{"MasterCharacterStatusWaterLimitId":610107000003,"Hp":650,"Mp":50,"PhyAtk":300,"PhyDef":250,"MagAtk":300,"MagDef":250,"Luck":30}]""");
        WriteTable("MasterCharacter", """[{"MasterCharacterId":600210305001,"Rarity":3,"MasterWeaponId":3201000021,"MasterCharacterLevelGroupId":2,"MasterCharacterStatusWaterLimitId":610107000003}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each group's exp in level order, the tome's exp, the serum, the ceiling in stat order and the character's ids");
        provider.CharacterLevelExpOf(1).Should().Equal(0, 10);
        provider.CharacterLevelExpOf(2).Should().Equal(0);
        provider.CharacterExpItemValueOf(1020002).Should().Be(50);
        provider.CharacterExpItemValueOf(1010001).Should().Be(0);
        provider.ItemPriceOf(1020002).Should().Be(60);
        provider.FindStatusWaterItem(1120003).Should().Be(new StatusWaterItemMasterInfo(1120003, 3, 5));
        provider.StatusWaterLimitOf(610107000003).Should().Equal(650, 50, 300, 250, 300, 250, 30);
        provider.GetCharacter(600210305001).Should().Be(new CharacterMasterInfo(600210305001, 3, 3201000021, 2, 610107000003));
    }

    [Fact(DisplayName = "Master data provider should find a shop exchange by id, and null for an unknown one")]
    public void Test22()
    {
        Given("one exchange of the Lucre Shop");
        WriteTable("MasterExchangeItem", """[{"ReleaseLabel":"release.initial","MasterExchangeItemId":42030001001,"MasterExchangeShopId":41000030001,"ExchangeConsumeType":0,"ExchangeComsumeItemId":401010001,"ExchangeAmount":5000,"MasterRewardGroupId":420034000056,"ExchangeLimitCount":3,"ExchangeResetType":2,"UnlockTargetMasterExchangeItemId":0,"Priority":0}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the exchange, and null for another id");
        provider.FindExchangeItem(42030001001).Should().Be(new ExchangeItemMasterInfo(42030001001, 0, 401010001, 5000, 420034000056, 3, 2, 0));
        provider.FindExchangeItem(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should read the equipment levels, the stones' experience, the sale prices and the defines")]
    public void Test23()
    {
        Given("the four tables, with a define that is larger than a whole number of 32 bits");
        WriteTable("MasterEquipmentLevel", """[{"MasterEquipmentLevelId":3003001004,"Level":4,"RequiredExp":360,"IsGrowSuboption":1,"Price":360,"RefineCost":4}]""");
        WriteTable("MasterEquipmentExpItem", """[{"MasterEquipmentExpItemId":1050001,"EfficacyValueType":1,"Value":10,"Price":200}]""");
        WriteTable("MasterEquipmentSellPrice", """[{"MasterEquipmentSellPriceId":3008000002,"Rarity":2,"Price":200,"BaseExp":60}]""");
        WriteTable("MasterDefineValue", """[{"MasterDefineValueId":1,"DefineName":"equipment.max_level_rarity_2","Value":8},{"MasterDefineValueId":2,"DefineName":"character.evolve_master_identity_id","Value":600100070001}]""");
        WriteTable("MasterEquipmentMainOption", """[{"MasterEquipmentMainOptionId":3004010101,"EquipmentType":1,"EfficacyType":4,"EfficacyValueType":2,"EnableDuplicatedWithSubOption":true}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each row");
        provider.EquipmentLevels.Should().Equal(new EquipmentLevelMasterInfo(4, 360, true, 360, 4));
        provider.EquipmentExpItems.Should().Equal(new EquipmentExpItemMasterInfo(1050001, 10));
        provider.FindEquipmentSellPrice(2).Should().Be(new EquipmentSellPriceMasterInfo(2, 200, 60));
        provider.DefineValueOf("equipment.max_level_rarity_2").Should().Be(8);
        provider.DefineValueOf("character.evolve_master_identity_id").Should().Be(600100070001);

        Then("I expect the main option under its own id, and none under another");
        provider.FindEquipmentMainOption(3004010101).Should().Be(new EquipmentMainOptionMasterInfo(3004010101, 4, 2, true));
        provider.FindEquipmentMainOption(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should find an item's price in the table of its kind, a mana board item's gem value, and zero when no table has it")]
    public void Test24()
    {
        Given("two of the item tables");
        WriteTable("MasterManaBoardItem", """[{"MasterManaBoardItemId":1044001,"Value":5,"Price":50}]""");
        WriteTable("MasterStaminaItem", """[{"MasterStaminaItemId":1061001,"Price":1000},{"MasterStaminaItemId":1061002,"Price":3000}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the prices");
        provider.ItemPriceOf(1044001).Should().Be(50);
        provider.ItemPriceOf(1061002).Should().Be(3000);
        provider.ItemPriceOf(1080002).Should().Be(0);

        Then("I expect the mana board item's gem value, and zero for another item");
        provider.ManaBoardItemGemPriceOf(1044001).Should().Be(5);
        provider.ManaBoardItemGemPriceOf(1061001).Should().Be(0);
    }

    [Fact(DisplayName = "Master data provider should read a weapon's type and default an unknown weapon to the lance")]
    public void Test25()
    {
        Given("a weapon table with one knife");
        WriteTable("MasterWeapon", """[{"MasterWeaponId":3201000021,"WeaponType":7}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the knife's type, and the lance for an unknown weapon");
        var knife = provider.WeaponTypeOf(3201000021);
        var unknown = provider.WeaponTypeOf(1);
        knife.Should().Be(7);
        unknown.Should().Be(8);
    }

    [Fact(DisplayName = "Master data provider should read each rank's stamina, the chapter's stamina type, the campaigns, the potions and the gem prices")]
    public void Test26()
    {
        Given("a rank, an event episode with a chapter, campaigns for the episode, the chapter and another, a potion and two gem prices");
        WriteTable("MasterUserLevel", """[{"Level":1,"RequiredExp":0,"MaxStamina":20,"MaxStaminaEvent":25}]""");
        WriteTable("MasterQuestEpisode", """[{"MasterQuestEpisodeId":200000020001,"StaminaType":2},{"MasterQuestEpisodeId":200000010000,"StaminaType":1}]""");
        WriteTable("MasterQuestChapter", """[{"MasterQuestChapterId":210020000101,"MasterQuestEpisodeId":200000020001,"ConsumeStamina":10},{"MasterQuestChapterId":210010000101,"MasterQuestEpisodeId":200000010000}]""");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.campaign","OpenAt":"2022/08/04 6:00:00","CloseAt":"2022/08/31 5:59:59","IsLocal":false}]""");
        WriteTable("MasterQuestCampaign", """[{"ReleaseLabel":"release.campaign","MasterQuestCampaignId":1,"MasterQuestEpisodeId":200000020001,"MasterQuestChapterId":0,"ConsumeStaminaRatio":5000},{"ReleaseLabel":"release.campaign","MasterQuestCampaignId":2,"MasterQuestEpisodeId":0,"MasterQuestChapterId":210020000101,"ConsumeStaminaRatio":2500},{"ReleaseLabel":"release.campaign","MasterQuestCampaignId":3,"MasterQuestEpisodeId":0,"MasterQuestChapterId":210020000102,"ConsumeStaminaRatio":0}]""");
        WriteTable("MasterStaminaItem", """[{"MasterStaminaItemId":1062001,"StaminaType":2,"Value":10,"Price":1000}]""");
        WriteTable("MasterStaminaProduct", """[{"MasterStaminaProductId":204010001,"StaminaType":1,"SortOrder":1,"Price":30},{"MasterStaminaProductId":204020003,"StaminaType":2,"SortOrder":3,"Price":50}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each read, with nothing for what is missing");
        provider.MaxStaminaOf(1, false).Should().Be(20);
        provider.MaxStaminaOf(1, true).Should().Be(25);
        provider.MaxStaminaOf(2, false).Should().Be(0);
        provider.GetQuestChapter(210020000101).StaminaType.Should().Be(QuestChapterMasterInfo.EventStaminaType);
        provider.GetQuestChapter(210020000101).UsesEventStamina.Should().BeTrue();
        provider.GetQuestChapter(210010000101).StaminaType.Should().Be(QuestChapterMasterInfo.NormalStaminaType);
        var window = new ReleaseWindow(new DateTime(2022, 8, 4, 6, 0, 0, DateTimeKind.Unspecified), new DateTime(2022, 8, 31, 5, 59, 59, DateTimeKind.Unspecified), false);
        provider.QuestCampaignsOf(210020000101, 200000020001).Should().BeEquivalentTo(
        [
            new QuestCampaignMasterInfo(200000020001, 0, 5000, window),
            new QuestCampaignMasterInfo(0, 210020000101, 2500, window),
        ]);
        provider.QuestCampaignsOf(210010000101, 200000010000).Should().BeEmpty();
        provider.FindStaminaItem(1062001).Should().Be(new StaminaItemMasterInfo(1062001, 2, 10));
        provider.FindStaminaItem(1061001).Should().BeNull();
        provider.StaminaGemPriceOf(1, 1).Should().Be(30);
        provider.StaminaGemPriceOf(2, 3).Should().Be(50);
        provider.StaminaGemPriceOf(1, 11).Should().Be(0);
    }

    [Fact(DisplayName = "Master data provider should find a piece's reset cost through its reset group and rarity, and null without one")]
    public void Test27()
    {
        Given("a piece in reset group 1001, and costs for that group and the old group 1");
        WriteTable("MasterEquipment", """[{"MasterEquipmentId":3001001101,"MasterEquipmentSeriesId":3002000001,"EquipmentType":1,"MasterEquipmentResetGroupId":1001},{"MasterEquipmentId":3001001102,"MasterEquipmentSeriesId":3002000001,"EquipmentType":2,"MasterEquipmentResetGroupId":0}]""");
        WriteTable("MasterEquipmentReset", """[{"MasterEquipmentResetId":3013000013,"MasterEquipmentResetGroupId":1,"Rarity":3,"RequiredItemAmount":3,"RequiredLucreValue":300},{"MasterEquipmentResetId":3013010013,"MasterEquipmentResetGroupId":1001,"Rarity":3,"RequiredItemAmount":1,"RequiredLucreValue":100000}]""");
        var provider = CreateProvider();

        When("I find the costs");
        var cost = provider.FindEquipmentReset(3001001101, 3);

        Then("I expect group 1001's ★3 cost, and null for another rarity, a piece without a group and an unknown piece");
        cost.Should().Be(new EquipmentResetMasterInfo(1, 100_000));
        provider.FindEquipmentReset(3001001101, 4).Should().BeNull();
        provider.FindEquipmentReset(3001001102, 3).Should().BeNull();
        provider.FindEquipmentReset(1, 3).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should find a weapon with its type, identity and custom type, and null for an unknown one")]
    public void Test28()
    {
        Given("a weapon table with Randi's custom sword");
        WriteTable("MasterWeapon", """[{"MasterWeaponId":3201000071,"WeaponType":10,"MasterIdentityId":600100010201,"CustomWeaponType":1}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the sword's columns, and null for an unknown weapon");
        var sword = provider.FindWeapon(3201000071);
        var unknown = provider.FindWeapon(1);
        sword.Should().Be(new WeaponMasterInfo(3201000071, 10, 600100010201, 1));
        sword!.IsCustom.Should().BeTrue();
        unknown.Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should answer empty results when the master data directory has no tables")]
    public void Test29()
    {
        When("I create the provider over an empty directory");
        var provider = CreateProvider();

        Then("I expect no lottery, no groups and no reward");
        provider.FindLottery(6002000101).Should().BeNull();
        provider.RateGroupsOf(2).Should().BeEmpty();
        provider.RewardsOf(7).Should().BeEmpty();
        provider.QuestRewardsOf(420013002000).Should().BeEmpty();
        provider.LotteryEquipmentsOf(520001002000).Should().BeEmpty();
        provider.EquipmentsOf(540000000001).Should().BeEmpty();
        provider.EquipmentMainOptionsOf(1).Should().BeEmpty();
        provider.EquipmentSubOptionsOf(1).Should().BeEmpty();
        provider.EquipmentSubOptionRatesOf(1).Should().BeEmpty();
        provider.EquipmentLevels.Should().BeEmpty();
        provider.EquipmentExpItems.Should().BeEmpty();
        provider.FindEquipmentSellPrice(1).Should().BeNull();
        provider.QuestMissionsOf(1010).Should().BeEmpty();
        provider.FindQuestTimeRank(280002000001).Should().BeNull();
        provider.DefineValueOf("EQUIPMENT_MAX_SUBOPTION_COUNT").Should().Be(0);
        provider.FindReward(411400000101).Should().BeNull();
        provider.QuestDropsOf(2017002).Should().BeEmpty();
        provider.FindQuestDrop(2017002001).Should().BeNull();
        provider.LoginBonusContentsOf(51000020001).Should().BeEmpty();
        provider.LotteryStepsOf(6002200412).Should().BeEmpty();
        provider.FindLotteryPointItem(6001020391).Should().BeNull();
        provider.FindExchangeItem(42030001001).Should().BeNull();
        provider.ManaBoardItemGemPriceOf(1041001).Should().Be(0);
        provider.LoginBonuses.Should().BeEmpty();
        provider.LotteryPointItems.Should().BeEmpty();
        provider.CharacterLevelExpOf(1).Should().BeEmpty();
        provider.CharacterExpItemValueOf(1020001).Should().Be(0);
        provider.FindStatusWaterItem(1120001).Should().BeNull();
        provider.StatusWaterLimitOf(610107000003).Should().BeEmpty();
        provider.UserLevelExp.Should().BeEmpty();
    }

    [Trait(GameData.Trait, GameData.Value)]
    [Fact(DisplayName = "Master data provider should read the game's real tables for the first story chapters and the tutorial lottery")]
    public void Test30()
    {
        Given("the game's extracted master data");
        var directory = RepositoryMasterDirectory();
        GameData.Require(Directory.Exists(directory), $"The extracted master data is not at {directory}.");

        When("I create the provider over it");
        var provider = new MasterDataProvider(new MasterDataOptions { Directory = directory }, GameCalendar.Today);

        Then("I expect chapter 210010002101 with its rewards and a lottery equipment reward");
        provider.GetQuestChapter(210010002101).Should()
            .Be(new QuestChapterMasterInfo(210010002101, 200000010002, 7, 8, 21, 700, 420014000001, 420013002000, 1010, 280002000004)
            {
                CanContinue = true,
                MaxContinueCount = 3,
                ContinueGemAmount = 50,
                ChapterNum = 1,
                ChapterUnlockValue = 210010001109,
                EpisodeType = 1,
            });
        provider.QuestRewardsOf(420013002000).Should().ContainSingle(reward => reward.IsLotteryEquipment);
        provider.LotteryEquipmentsOf(520001002000).Should().NotBeEmpty();

        Then("I expect the tutorial lottery to draw from one rate group of twelve characters");
        var tutorial = provider.FindLottery(6002000101)!;
        tutorial.LimitDrawCount.Should().Be(1);
        var rewards = provider.RateGroupsOf(tutorial.MasterLotteryRateGroupId)
            .SelectMany(group => provider.RewardsOf(group.MasterLotteryRewardGroupId)).ToList();
        rewards.Should().HaveCount(12).And.OnlyContain(reward => reward.IsCharacter);

        Then("I expect the companion's rarity, weapon, attribute, sell lottery, status rows and weapon type");
        provider.GetCharacter(600210305001).Should().Be(
            new CharacterMasterInfo(600210305001, 3, 3201000021, 1, 610107000003, 600100010305)
            {
                Attribute = 5,
                MasterSellItemLotteryGroupId2 = 2,
                MasterCharacterStatusId = 600310305001,
                MasterCharacterAwakingStatusId = 600410305001,
            });
        provider.WeaponTypeOf(3201000021).Should().Be(7);
    }

    [Fact(DisplayName = "Master data provider should read the user levels' exp in level order")]
    public void Test31()
    {
        Given("three user levels listed out of order");
        WriteTable("MasterUserLevel", """[{"MasterUserLevelId":201000003,"Level":3,"RequiredExp":6,"MaxStamina":35},{"MasterUserLevelId":201000001,"Level":1,"RequiredExp":0,"MaxStamina":20},{"MasterUserLevelId":201000002,"Level":2,"RequiredExp":3,"MaxStamina":28}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each level's exp from level 1 up");
        provider.UserLevelExp.Should().Equal(0, 3, 6);
    }

    [Fact(DisplayName = "Master data provider should read each mission group in order and the quest time ranks")]
    public void Test32()
    {
        Given("two missions of group 1010 listed out of order, one of group 1011, and a time rank");
        WriteTable("MasterQuestMission", """
            [
              {"MasterQuestMissionId":280003101002,"MasterQuestMissionGroupId":1010,"MissionType":1,"RequiredValue":4,"Order":2,"MasterRewardGroupId":420012000001},
              {"MasterQuestMissionId":280003101001,"MasterQuestMissionGroupId":1010,"MissionType":16,"RequiredValue":0,"Order":1,"MasterRewardGroupId":420012000002},
              {"MasterQuestMissionId":280003101102,"MasterQuestMissionGroupId":1011,"MissionType":3,"Order":2,"MasterRewardGroupId":420012000001}
            ]
            """);
        WriteTable("MasterQuestTimeRank", """[{"MasterQuestTimeRankId":280002000001,"RankSTime":40,"RankSBonusRate":2000,"RankATime":60,"RankBTime":80}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect group 1010's missions in order, an unknown group empty, and the time rank");
        provider.QuestMissionsOf(1010).Should().Equal(
            new QuestMissionMasterInfo(280003101001, 16, 0, 420012000002),
            new QuestMissionMasterInfo(280003101002, 1, 4, 420012000001));
        provider.QuestMissionsOf(1011).Should().ContainSingle();
        provider.QuestMissionsOf(9999).Should().BeEmpty();
        provider.FindQuestTimeRank(280002000001).Should().Be(new QuestTimeRankMasterInfo(280002000001, 40, 60, 80, RankSBonusRate: 2000));
        provider.FindQuestTimeRank(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should read missions, keeping the trigger only for missions that wait on another mission")]
    public void Test33()
    {
        Given("a mission chain, a mission whose trigger column is set but not used, and the release table");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.initial","OpenAt":"2021/11/24 6:00:00","CloseAt":"","IsLocal":false}]""");
        WriteTable("MasterMission", """
            [
              {"ReleaseLabel":"release.initial","MasterMissionId":8001010002,"MissionCategory":1,"MissionType":1,"MissionUnlockingType":1,"UnlockingTriggerId":8001010001,"ConditionValueN":14,"ConditionValueA":"","ConditionValueB":"","MasterRewardGroupId":420021000020,"Point":1},
              {"ReleaseLabel":"release.later","MasterMissionId":8001020003,"MissionCategory":2,"MissionType":95,"MissionUnlockingType":0,"UnlockingTriggerId":8001011003,"ConditionValueN":1,"ConditionValueA":"2,7","ConditionValueB":"4","MasterRewardGroupId":0,"Point":1}
            ]
            """);

        When("I read them");
        var provider = CreateProvider();

        Then("I expect the chain's trigger kept, the unused trigger dropped, and an unknown release never open");
        var chained = provider.FindMission(8001010002)!;
        var daily = provider.FindMission(8001020003)!;
        chained.Should().Be(new MissionMasterInfo(
            8001010002, 1, 1, 8001010001, 14, string.Empty, string.Empty, 420021000020, 1, new ReleaseWindow(new DateTime(2021, 11, 24, 6, 0, 0), null, false)));
        daily.UnlockingTriggerId.Should().Be(0);
        daily.IsDaily.Should().BeTrue();
        daily.TargetIdsA.Should().Equal(2, 7);
        daily.ConditionB.Should().Be(4);
        daily.Release.Should().Be(ReleaseWindow.Never);
        provider.Missions.Should().HaveCount(2);
        provider.FindMission(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should read bingo sheets in group and index order, with their cells by position and their line rewards")]
    public void Test34()
    {
        Given("two sheets of one group listed out of order, and cells out of order");
        WriteTable("MasterBingoMissionSheet", """
            [
              {"MasterBingoMissionSheetId":8003020002,"BingoSheetCategory":2,"GroupId":2000,"Index":2,"CompleteRewardGroupId":420021000101},
              {"MasterBingoMissionSheetId":8003020001,"BingoSheetCategory":2,"GroupId":2000,"Index":1,"BingoLineRewardGroupId1":420021000122,"BingoLineRewardGroupId8":420021000129,"CompleteRewardGroupId":420021000101}
            ]
            """);
        WriteTable("MasterBingoMissionCell", """
            [
              {"MasterBingoMissionCellId":8004200012,"MasterBingoMissionSheetId":8003020001,"Position":2,"MasterMissionId":8001050002},
              {"MasterBingoMissionCellId":8004200011,"MasterBingoMissionSheetId":8003020001,"Position":1,"MasterMissionId":8001050001}
            ]
            """);

        When("I read the sheets");
        var sheets = CreateProvider().BingoSheets;

        Then("I expect the first sheet first, its cells by position, and its first and eighth line rewards");
        sheets.Select(sheet => sheet.MasterBingoMissionSheetId).Should().Equal(8003020001, 8003020002);
        sheets[0].Cells.Should().Equal(new BingoCellMasterInfo(1, 8001050001), new BingoCellMasterInfo(2, 8001050002));
        sheets[0].LineRewardGroupIdOf(1).Should().Be(420021000122);
        sheets[0].LineRewardGroupIdOf(8).Should().Be(420021000129);
        sheets[0].LineRewardGroupIdOf(9).Should().Be(0);
        sheets[1].Cells.Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should read the mission levels in level order")]
    public void Test35()
    {
        Given("the mission achievement table, out of order");
        WriteTable("MasterMissionAchievement", """
            [
              {"MasterMissionAchievementId":8005000002,"FromLevel":2,"ToLevel":301,"RequiredPoint":10,"MasterRewardGroupId":420021001000},
              {"MasterMissionAchievementId":8005000001,"FromLevel":1,"ToLevel":1,"RequiredPoint":0,"MasterRewardGroupId":420021001000}
            ]
            """);

        When("I read them");
        var levels = CreateProvider().MissionAchievements;

        Then("I expect level 1 first");
        levels.Should().Equal(new MissionAchievementMasterInfo(1, 1, 0, 420021001000), new MissionAchievementMasterInfo(2, 301, 10, 420021001000));
    }

    [Fact(DisplayName = "Master data provider should read fixed equipment with its sub-options, and return null for unknown fixed equipment")]
    public void Test36()
    {
        Given("a fixed piece with two sub-options listed out of order");
        WriteTable("MasterFixedEquipment", """[{"MasterFixedEquipmentId":3014001101,"MasterEquipmentId":3001001101,"Rarity":3,"Level":12,"MasterEquipmentMainOptionId":3004010101}]""");
        WriteTable("MasterFixedEquipmentSubOption", """
            [
              {"MasterFixedEquipmentSubOptionId":3015011012,"MasterFixedEquipmentId":3014001101,"MasterEquipmentSubOptionId":3006030611,"ValueUpCount":0,"Value":10230},
              {"MasterFixedEquipmentSubOptionId":3015011011,"MasterFixedEquipmentId":3014001101,"MasterEquipmentSubOptionId":3006030102,"ValueUpCount":2,"Value":10620}
            ]
            """);

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect its piece, level and sub-options in table id order");
        var piece = provider.FindFixedEquipment(3014001101)!;
        piece.Should().BeEquivalentTo(new FixedEquipmentMasterInfo(
            3014001101, 3001001101, 3, 12, 3004010101, [new(3006030102, 10620, 2), new(3006030611, 10230, 0)]));
        provider.FindFixedEquipment(1).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should give a chapter the episode type of its episode")]
    public void Test37()
    {
        Given("a training episode and one of its chapters");
        WriteTable("MasterQuestEpisode", """[{"MasterQuestEpisodeId":2101,"EpisodeType":2}]""");
        WriteTable("MasterQuestChapter", """[{"MasterQuestChapterId":210020001101,"MasterQuestEpisodeId":2101}]""");

        When("I get the chapter");
        var chapter = CreateProvider().GetQuestChapter(210020001101);

        Then("I expect the training episode type");
        chapter.EpisodeType.Should().Be(2);
    }

    [Fact(DisplayName = "Master data provider should read the abysses, their try prices and the tower and abyss floor rewards by episode")]
    public void Test38()
    {
        Given("an abyss, its try prices out of order, and floor rewards of the tower and the abyss, one of them never released");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.initial","OpenAt":"2021/11/24 6:00:00","CloseAt":"","IsLocal":false}]""");
        WriteTable("MasterAbyss", """
            [{"ReleaseLabel":"release.initial","MasterAbyssId":900100000002,"MasterQuestEpisodeId":200000041010,"TopFloorNumber":100,"TopSectionNumber":10,"MaxChallengeCount":2,"MaxRecoveryChallengeCount":5,"DefaultCharacterUseCount":2}]
            """);
        WriteTable("MasterAbyssProduct", """
            [
              {"ReleaseLabel":"release.initial","MasterAbyssProductId":900200000002,"SortOrder":2,"Price":200},
              {"ReleaseLabel":"release.initial","MasterAbyssProductId":900200000001,"SortOrder":1,"Price":100}
            ]
            """);
        WriteTable("MasterRewardTowerClear", """
            [
              {"ReleaseLabel":"release.initial","MasterRewardTowerClearId":330004000110,"MasterRewardTowerClearGroupId":200000040001,"TowerRewardType":1,"MasterRewardGroupId":420035001003,"TargetFloor":10,"IsRepeat":0},
              {"ReleaseLabel":"release.later","MasterRewardTowerClearId":330004000120,"MasterRewardTowerClearGroupId":200000040001,"TowerRewardType":1,"MasterRewardGroupId":420035001004,"TargetFloor":20,"IsRepeat":0}
            ]
            """);
        WriteTable("MasterRewardAbyssClear", """
            [{"ReleaseLabel":"release.initial","MasterRewardAbyssClearId":350004101001,"MasterRewardAbyssClearGroupId":200000041010,"MasterRewardGroupId":420035002001,"TargetFloor":10,"IsRepeat":0}]
            """);

        When("I read them");
        var provider = CreateProvider();

        Then("I expect the abyss found by id and by episode, each try's price with the last price past the list, and the rewards by episode");
        var initial = new ReleaseWindow(new DateTime(2021, 11, 24, 6, 0, 0), null, false);
        var abyss = new AbyssMasterInfo(900100000002, 200000041010, 100, 10, 2, 5, 2, initial);
        provider.Abysses().Should().Equal(abyss);
        provider.FindAbyss(900100000002).Should().Be(abyss);
        provider.FindAbyss(1).Should().BeNull();
        provider.AbyssOfEpisode(200000041010).Should().Be(abyss);
        provider.AbyssOfEpisode(200000040001).Should().BeNull();
        abyss.FloorsPerSection.Should().Be(10);
        provider.AbyssRecoveryPriceOf(1).Should().Be(100);
        provider.AbyssRecoveryPriceOf(2).Should().Be(200);
        provider.AbyssRecoveryPriceOf(5).Should().Be(200);
        provider.TowerClearRewardsOf(200000040001).Should().Equal(
            new FloorRewardMasterInfo(330004000110, 420035001003, 10, initial),
            new FloorRewardMasterInfo(330004000120, 420035001004, 20, ReleaseWindow.Never));
        provider.AbyssClearRewardsOf(200000041010).Should().Equal(new FloorRewardMasterInfo(350004101001, 420035002001, 10, initial));
        provider.AbyssClearRewardsOf(200000040001).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should price abyss tries at zero when the game has no try prices")]
    public void Test39()
    {
        When("I read master data that has no abyss tables");
        var provider = CreateProvider();

        Then("I expect no abysses and free tries");
        provider.Abysses().Should().BeEmpty();
        provider.AbyssRecoveryPriceOf(1).Should().Be(0);
    }

    [Fact(DisplayName = "Master data provider should read the events with their release and result windows, the rank rewards best rank first, and the episodes with a play limit")]
    public void Test40()
    {
        Given("an event table, a rank reward table and an episode table with one limited and one unlimited episode");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.event","OpenAt":"2022/05/20 6:00:00","CloseAt":"2022/06/03 5:59:59","IsLocal":false},{"ReleaseLabel":"release.result","OpenAt":"2022/06/06 6:00:00","CloseAt":"","IsLocal":false}]""");
        WriteTable("MasterEvent", """[{"ReleaseLabel":"release.event","MasterEventId":320000001001,"MasterQuestEpisodeId":200000032001,"EventType":3,"IsFullParty":false,"ResultReleaseLabel":"release.result"},{"MasterEventId":330000001001,"MasterQuestEpisodeId":200000033001,"EventType":1,"IsFullParty":true}]""");
        WriteTable("MasterEventRankingReward", """[{"MasterEventRankingRewardId":340000100112,"MasterEventId":320000001001,"MaxRank":2,"MinRank":3,"MasterRewardGroupId":420054100002},{"MasterEventRankingRewardId":340000100111,"MasterEventId":320000001001,"MaxRank":1,"MinRank":1,"MasterRewardGroupId":420054100001}]""");
        WriteTable("MasterQuestEpisode", """[{"MasterQuestEpisodeId":200000031003,"DefaultPlayCount":3,"PlayCountResetType":1},{"MasterQuestEpisodeId":200000031004,"DefaultPlayCount":0,"PlayCountResetType":0}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect both events, the ranked one with its windows, and an unknown event or episode missing");
        var ranked = provider.FindEvent(320000001001);
        var byEpisode = provider.EventOfEpisode(200000033001);
        provider.Events().Should().HaveCount(2);
        ranked.Should().Be(new EventMasterInfo(
            320000001001,
            200000032001,
            EventMasterInfo.RankingType,
            false,
            new ReleaseWindow(new DateTime(2022, 5, 20, 6, 0, 0, DateTimeKind.Unspecified), new DateTime(2022, 6, 3, 5, 59, 59, DateTimeKind.Unspecified), false),
            new ReleaseWindow(new DateTime(2022, 6, 6, 6, 0, 0, DateTimeKind.Unspecified), null, false)));
        ranked!.IsRanking.Should().BeTrue();
        byEpisode!.IsRanking.Should().BeFalse();
        provider.FindEvent(1).Should().BeNull();
        provider.EventOfEpisode(1).Should().BeNull();

        Then("I expect the rewards best rank first, and none for another event");
        provider.RankingRewardsOf(320000001001).Select(reward => reward.MasterEventRankingRewardId).Should().Equal(340000100111, 340000100112);
        provider.RankingRewardsOf(1).Should().BeEmpty();

        Then("I expect a limit only for the limited episode");
        provider.FindPlayLimit(200000031003).Should().Be(new EpisodePlayLimitMasterInfo(200000031003, 3, PlayCountReset.Daily));
        provider.FindPlayLimit(200000031004).Should().BeNull();
    }

    [Fact(DisplayName = "Master data provider should move every release window forward by the calendar shift, so a past event opens again")]
    public void Test41()
    {
        Given("an event window in May 2022 and a calendar 236 weeks back");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.event","OpenAt":"2022/05/20 6:00:00","CloseAt":"2022/06/03 5:59:59","IsLocal":false}]""");
        WriteTable("MasterEvent", """[{"ReleaseLabel":"release.event","MasterEventId":320000001001,"MasterQuestEpisodeId":200000032001,"EventType":3}]""");

        When("I read the event");
        var window = new MasterDataProvider(new MasterDataOptions { Directory = _directory }, GameCalendar.WeeksBack(236))
            .FindEvent(320000001001)!.Release;

        Then("I expect the window 236 weeks later, open on the shifted date");
        window.OpenAt.Should().Be(new DateTime(2022, 5, 20, 6, 0, 0, DateTimeKind.Unspecified).AddDays(7 * 236));
        window.IsOpenAt(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero), GameRegion.Americas).Should().BeFalse();
        window.IsOpenAt(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), GameRegion.Americas).Should().BeTrue();
    }

    [Fact(DisplayName = "Master data check should pass when every table was built with this version's layouts")]
    public void Test42()
    {
        Given("master data built with this version's layouts");
        WriteBuiltTables();

        When("I check it");
        var check = () => MasterDataCheck.Ensure(_directory, MasterDataProvider.Tables);

        Then("I expect no complaint");
        check.Should().NotThrow();
    }

    [Theory(DisplayName = "Master data check should refuse the data and say to run start when ")]
    [InlineData("the folder does not exist", "folder", "There is no master data in")]
    [InlineData("it was built before layouts were recorded", "layouts", "was built for another version of Gareth")]
    [InlineData("it was built for other layouts", "other", "was built for another version of Gareth")]
    [InlineData("a table is missing", "table", "lacks MasterEvent")]
    public void Test43(string _, string problem, string expected)
    {
        Given("master data with that problem");
        WriteBuiltTables();
        var directory = problem == "folder" ? Path.Combine(_directory, "missing") : _directory;
        var layouts = Path.Combine(_directory, MasterTableLayouts.LayoutsFile);
        if (problem == "layouts")
        {
            File.Delete(layouts);
        }

        if (problem == "other")
        {
            File.AppendAllText(layouts, "MasterNew: Id LongNumber 0\n");
        }

        if (problem == "table")
        {
            File.Delete(Path.Combine(_directory, "MasterEvent.json"));
        }

        When("I check it");
        var check = () => MasterDataCheck.Ensure(directory, MasterDataProvider.Tables);

        Then("I expect it refused, with what to do");
        check.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(expected).And.EndWith("Run ./gareth start, which rebuilds it from your APK. Players are not changed.");
    }

    [Fact(DisplayName = "Master data provider should only read columns that the tools build into the rows it reads whole")]
    public void Test44()
    {
        Given("every column of every table the tools build");
        var columns = MasterDataProvider.Tables
            .SelectMany(table => table.Columns.Select(column => column.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        When("I list the properties of the rows the provider reads");
        var read = typeof(MasterDataProvider)
            .GetNestedTypes(BindingFlags.NonPublic)
            .Where(type => type.Name.EndsWith("Row", StringComparison.Ordinal) && type.GetConstructor(Type.EmptyTypes) is not null)
            .SelectMany(type => type.GetProperties().Where(property => property.CanWrite).Select(property => $"{type.Name}.{property.Name}"))
            .ToList();

        Then("I expect each to be a column the tools build");
        read.Should().NotBeEmpty();
        read.Where(name => !columns.Contains(name[(name.IndexOf('.', StringComparison.Ordinal) + 1)..])).Should().BeEmpty();
    }

    #region Helpers

    private void WriteBuiltTables()
    {
        foreach (var table in MasterDataProvider.Tables)
        {
            WriteTable(table.Name, "[]");
        }

        File.WriteAllText(Path.Combine(_directory, MasterTableLayouts.LayoutsFile), MasterTableLayouts.TextOf(MasterDataProvider.Tables));
    }

    private MasterDataProvider CreateProvider() => new(new MasterDataOptions { Directory = _directory }, GameCalendar.Today);

    [Fact(DisplayName = "Master data provider should give an episode's memory gem to the Normal chapter of its highest memory gem area only")]
    public void Test45()
    {
        Given("an episode with a gem and areas 1 and 2, a hard chapter with a higher area, and an episode with no gem");
        WriteTable("MasterQuestEpisode", """
            [
              {"MasterQuestEpisodeId":200000010001,"MasterMemoryGemId":4001110001,"StaminaType":1},
              {"MasterQuestEpisodeId":200000010009,"MasterMemoryGemId":0,"StaminaType":1}
            ]
            """);
        WriteTable("MasterQuestChapter", """
            [
              {"MasterQuestChapterId":210010001108,"MasterQuestEpisodeId":200000010001,"Difficulty":1,"MemoryGemUnlockArea":1},
              {"MasterQuestChapterId":210010001109,"MasterQuestEpisodeId":200000010001,"Difficulty":1,"MemoryGemUnlockArea":2},
              {"MasterQuestChapterId":210010001110,"MasterQuestEpisodeId":200000010001,"Difficulty":1,"MemoryGemUnlockArea":0},
              {"MasterQuestChapterId":210020001101,"MasterQuestEpisodeId":200000010001,"Difficulty":2,"MemoryGemUnlockArea":3},
              {"MasterQuestChapterId":210010009101,"MasterQuestEpisodeId":200000010009,"Difficulty":1,"MemoryGemUnlockArea":5}
            ]
            """);

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the gem on the area 2 chapter only");
        provider.GetQuestChapter(210010001109).MasterMemoryGemId.Should().Be(4001110001);
        new long[] { 210010001108, 210010001110, 210020001101, 210010009101 }
            .Select(id => provider.GetQuestChapter(id).MasterMemoryGemId).Should().AllBeEquivalentTo(0L);
    }

    [Fact(DisplayName = "Master data provider should read the memory gems, their levels in order, their level caps, sell prices and exp items")]
    public void Test46()
    {
        Given("one gem of each table");
        WriteTable("MasterMemoryGem", """[{"MasterMemoryGemId":4001010001,"Rarity":4,"MasterMemoryGemLevelGroupId":1,"MemoryGemType":0,"LimitbreakTargetMemoryGemId":0,"LimitbreakMaterialMemoryGemId":4001010001}]""");
        WriteTable("MasterMemoryGemLevel", """[{"MasterMemoryGemLevelGroupId":1,"Level":2,"RequiredExp":26,"Price":0,"RefineCost":1},{"MasterMemoryGemLevelGroupId":1,"Level":1,"RequiredExp":0,"Price":0,"RefineCost":1}]""");
        WriteTable("MasterMemoryGemLimitBreak", """[{"Rarity":4,"LimitBreakCount":2,"SpiritMagicLevel":4,"MaxLevel":50}]""");
        WriteTable("MasterMemoryGemSellPrice", """[{"MasterMemoryGemSellPriceId":4005000004,"Rarity":4,"Price":1000}]""");
        WriteTable("MasterMemoryGemExpItem", """[{"MasterMemoryGemExpItemId":1030003,"Value":400,"Price":1800}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect each value, and nothing for what the tables do not have");
        provider.FindMemoryGem(4001010001).Should().Be(new MemoryGemMasterInfo(4001010001, 4, 1, 0, 0, 4001010001));
        provider.FindMemoryGem(4001010002).Should().BeNull();
        provider.MemoryGemLevelsOf(1).Should().Equal(new MemoryGemLevelMasterInfo(1, 0, 0, 1), new MemoryGemLevelMasterInfo(2, 26, 0, 1));
        provider.MemoryGemLevelsOf(2).Should().BeEmpty();
        provider.MemoryGemMaxLevelOf(4, 2).Should().Be(50);
        provider.MemoryGemMaxLevelOf(4, 5).Should().Be(0);
        provider.MemoryGemSellPriceOf(4).Should().Be(1000);
        provider.MemoryGemExpItemValueOf(1030003).Should().Be(400);
        provider.ItemPriceOf(1030003).Should().Be(1800);
    }

    [Trait(GameData.Trait, GameData.Value)]
    [Fact(DisplayName = "Master data provider should find the fifteen story episode gems in the game's real tables, on the chapters the game shows them for")]
    public void Test47()
    {
        Given("the game's extracted master data, built by a Gareth that reads memory gems");
        var directory = RepositoryMasterDirectory();
        GameData.Require(File.Exists(Path.Combine(directory, "MasterMemoryGem.json")), $"The memory gem tables are not in {directory}.");

        When("I create the provider over it");
        var provider = new MasterDataProvider(new MasterDataOptions { Directory = directory }, GameCalendar.Today);

        Then("I expect 1-9 to give the first episode's gem, and 1-8 none");
        provider.GetQuestChapter(210010001109).MasterMemoryGemId.Should().Be(4001110001);
        provider.GetQuestChapter(210010001108).MasterMemoryGemId.Should().Be(0);
        provider.GetQuestChapter(210011006110).MasterMemoryGemId.Should().Be(4001110017);
        provider.FindMemoryGem(4001110001)!.Rarity.Should().Be(3);
        provider.MemoryGemMaxLevelOf(3, 0).Should().Be(30);
        provider.MemoryGemLevelsOf(1).Should().HaveCount(60);
    }

    [Fact(DisplayName = "Master data provider should list each event with dates once, at the times the game shows, whatever the calendar")]
    public void Test48()
    {
        Given("two episodes of one story event, a ranked event, an event with no opening time, one with no release, one with no label, and a story episode");
        WriteTable("MasterQuestEpisode", """
            [
              {"ReleaseLabel":"release.event_scenario_1","MasterQuestEpisodeId":200000040002,"EpisodeType":4},
              {"ReleaseLabel":"release.event_scenario_1","MasterQuestEpisodeId":200000040001,"EpisodeType":4},
              {"ReleaseLabel":"release.event_ranking_202205_1","MasterQuestEpisodeId":200000032001,"EpisodeType":4},
              {"ReleaseLabel":"release.event_never","MasterQuestEpisodeId":200000049001,"EpisodeType":4},
              {"ReleaseLabel":"release.event_unknown","MasterQuestEpisodeId":200000049002,"EpisodeType":4},
              {"ReleaseLabel":"","MasterQuestEpisodeId":200000049003,"EpisodeType":4},
              {"ReleaseLabel":"release.initial","MasterQuestEpisodeId":200000010001,"EpisodeType":1}
            ]
            """);
        WriteTable("MasterRelease", """
            [
              {"ReleaseLabel":"release.event_scenario_1","OpenAt":"2022/05/20 6:00:00","CloseAt":"2022/06/03 5:59:59","IsLocal":false},
              {"ReleaseLabel":"release.event_ranking_202205_1","OpenAt":"2022/05/01 6:00:00","CloseAt":"","IsLocal":false},
              {"ReleaseLabel":"release.event_never","OpenAt":"","CloseAt":"","IsLocal":false},
              {"ReleaseLabel":"release.initial","OpenAt":"2021/11/24 6:00:00","CloseAt":"","IsLocal":false}
            ]
            """);

        When("I list the events of a provider 236 weeks back");
        var schedule = new MasterDataProvider(new MasterDataOptions { Directory = _directory }, GameCalendar.WeeksBack(236)).EventSchedule();

        Then("I expect the ranked event then the story event under its first episode, at their own dates");
        schedule.Should().Equal(
            new EventScheduleMasterInfo(200000032001, "release.event_ranking_202205_1", new DateTimeOffset(2022, 5, 1, 6, 0, 0, TimeSpan.Zero), null),
            new EventScheduleMasterInfo(
                200000040001, "release.event_scenario_1", new DateTimeOffset(2022, 5, 20, 6, 0, 0, TimeSpan.Zero), new DateTimeOffset(2022, 6, 3, 5, 59, 59, TimeSpan.Zero)));
    }

    private void WriteTable(string table, string json) => File.WriteAllText(Path.Combine(_directory, $"{table}.json"), json);

    private static string RepositoryMasterDirectory() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "server", "master"));

    #endregion

    [Fact(DisplayName = "Master data provider should give a chapter its episode's event points, and keep only the episode's character bonuses for event points")]
    public void Test49()
    {
        Given("a story event episode with its event points, one chapter, and bonus rows of each target and bonus type");
        WriteTable("MasterQuestEpisode", """[{"MasterQuestEpisodeId":200000030008,"EventType":1,"EventPointId":401020047,"HardEventPointId":401020048}]""");
        WriteTable("MasterQuestChapter", """[{"MasterQuestChapterId":210030008117,"MasterQuestEpisodeId":200000030008}]""");
        WriteTable("MasterQuestBonus", """[{"MasterQuestBonusId":1,"MasterQuestEpisodeId":200000030008,"TargetType":1,"BonusTargetId":600210105001,"BonusType":1,"Ratio":15000,"LimitBreakCount":0},{"MasterQuestBonusId":2,"MasterQuestEpisodeId":200000030008,"TargetType":1,"BonusTargetId":600210105001,"BonusType":2,"Ratio":15000,"LimitBreakCount":0},{"MasterQuestBonusId":3,"MasterQuestEpisodeId":200000030008,"TargetType":2,"BonusTargetId":4001000001,"BonusType":1,"Ratio":15000,"LimitBreakCount":0}]""");

        When("I create the provider");
        var provider = CreateProvider();

        Then("I expect the chapter's event points, and the normal character bonus only");
        var chapter = provider.GetQuestChapter(210030008117);
        chapter.EventPointId.Should().Be(401020047);
        chapter.HardEventPointId.Should().Be(401020048);
        provider.QuestBonusesOf(200000030008).Should().Equal(new QuestBonusMasterInfo(600210105001, 0, 15000));
        provider.QuestBonusesOf(1).Should().BeEmpty();
    }

    [Fact(DisplayName = "Master data provider should list every weapon type with a level ladder in order, even one no weapon uses")]
    public void Test50()
    {
        Given("a weapon of type 7 and level ladders for types 1, 6 and 7");
        WriteTable("MasterWeapon", """[{"MasterWeaponId":3201000021,"WeaponType":7}]""");
        WriteTable("MasterUserWeaponLevel", """[{"WeaponType":7,"Level":1,"RequiredExp":0},{"WeaponType":6,"Level":1,"RequiredExp":0},{"WeaponType":1,"Level":1,"RequiredExp":0}]""");

        When("I list the weapon types");
        var weaponTypes = CreateProvider().WeaponTypes();

        Then("I expect types 1, 6 and 7 in order");
        weaponTypes.Should().Equal(1, 6, 7);
    }

    [Fact(DisplayName = "Master data provider should load the status and equipment option tables used by party power")]
    public void Test51()
    {
        Given("the character, gem and equipment status tables required for power");
        WriteTable("MasterCharacter", """[{"MasterCharacterId":100,"MasterCharacterStatusId":101,"MasterCharacterAwakingStatusId":102}]""");
        WriteTable("MasterCharacterStatus", """[{"MasterCharacterStatusId":101,"MinHp":10,"MinMp":2,"MinPhyAtk":3,"MinPhyDef":4,"MinMagAtk":5,"MinMagDef":6,"MinLuck":7,"MaxHp":100,"MaxMp":20,"MaxPhyAtk":30,"MaxPhyDef":40,"MaxMagAtk":50,"MaxMagDef":60,"MaxLuck":70,"LimitbreakMaxHp":200,"LimitbreakMaxMp":21,"LimitbreakMaxPhyAtk":31,"LimitbreakMaxPhyDef":41,"LimitbreakMaxMagAtk":51,"LimitbreakMaxMagDef":61,"LimitbreakMaxLuck":71}]""");
        WriteTable("MasterCharacterAwakingStatus", """[{"MasterCharacterAwakingStatusId":102,"MaxHp":300,"MaxMp":22,"MaxPhyAtk":32,"MaxPhyDef":42,"MaxMagAtk":52,"MaxMagDef":62,"MaxLuck":72}]""");
        WriteTable("MasterMemoryGem", """[{"MasterMemoryGemId":200,"MasterMemoryGemStatusId":201}]""");
        WriteTable("MasterMemoryGemStatus", """[{"MasterMemoryGemStatusId":201,"MinHp":1,"MaxHp":100,"MaxPhyAtk":50}]""");
        WriteTable("MasterMemoryGemRarityStatus", """[{"MasterMemoryGemRarityStatusId":202,"Rarity":4,"Level":40,"Hp":287,"PhyAtk":289,"PhyDef":231,"MagAtk":140,"MagDef":112}]""");
        WriteTable("MasterEquipmentMainOption", """[{"MasterEquipmentMainOptionId":300,"EquipmentType":1,"EfficacyType":1,"EfficacyValueType":1,"MasterEquipmentMainOptionEffectGroupId":301,"MainOptionStatusGroupId":302}]""");
        WriteTable("MasterEquipmentMainOptionEffect", """[{"MasterEquipmentMainOptionEffectId":303,"MasterEquipmentMainOptionEffectGroupId":301,"Rarity":5,"EfficacyType":1,"EfficacyValueType":1,"DefaultValue":92,"UpValue":14,"MaxValue":358}]""");
        WriteTable("MasterEquipmentMainOptionStatus", """[{"MasterEquipmentMainOptionStatusId":304,"GroupId":302,"Level":20,"Value":265}]""");
        WriteTable("MasterEquipment", """[{"MasterEquipmentId":400,"MasterEquipmentSeriesId":401,"EquipmentType":1}]""");
        WriteTable("MasterEquipmentSeries", """[{"MasterEquipmentSeriesId":401,"EfficacyTarget":1,"EfficacyType":3,"EfficacyValueType":2,"Value":11800,"MasterEquipmentFilterId":402}]""");

        When("I create the master data provider");
        var provider = CreateProvider();

        Then("I expect it to find the stat ranges, milestones, option values and set bonus");
        provider.GetCharacter(100).MasterCharacterStatusId.Should().Be(101);
        provider.GetCharacter(100).MasterCharacterAwakingStatusId.Should().Be(102);
        provider.FindCharacterStatus(101).Should().Be(new CharacterStatusMasterInfo(
            101,
            new CombatStats(10, 2, 3, 4, 5, 6, 7),
            new CombatStats(100, 20, 30, 40, 50, 60, 70),
            new CombatStats(200, 21, 31, 41, 51, 61, 71)));
        provider.FindCharacterAwakingStatus(102).Should().Be(new CombatStats(300, 22, 32, 42, 52, 62, 72));
        provider.FindCharacterStatus(999).Should().BeNull();
        provider.FindMemoryGem(200)!.MasterMemoryGemStatusId.Should().Be(201);
        provider.FindMemoryGemStatus(201).Should().Be(new MemoryGemStatusMasterInfo(
            201, new CombatStats(1, 0, 0, 0, 0, 0, 0), new CombatStats(100, 0, 50, 0, 0, 0, 0)));
        provider.FindMemoryGemRarityStatus(4, 40).Should().Be(new CombatStats(287, 0, 289, 231, 140, 112, 0));
        provider.FindMemoryGemRarityStatus(4, 41).Should().Be(new CombatStats(287, 0, 289, 231, 140, 112, 0));
        provider.FindMemoryGemRarityStatus(4, 39).Should().BeNull();
        provider.FindEquipmentMainOption(300)!.MainOptionStatusGroupId.Should().Be(302);
        provider.FindEquipmentMainOption(300)!.MasterEquipmentMainOptionEffectGroupId.Should().Be(301);
        provider.FindEquipmentMainOptionEffect(301, 5).Should().Be(
            new EquipmentMainOptionEffectMasterInfo(301, 5, 1, 1, 92, 14, 358));
        provider.FindEquipmentMainOptionStatus(302, 20).Should().Be(265);
        provider.FindEquipmentMainOptionStatus(302, 1).Should().Be(0);
        provider.FindEquipment(400).Should().Be(new EquipmentMasterInfo(400, 1) { MasterEquipmentSeriesId = 401 });
        provider.FindEquipmentSeries(401).Should().Be(new EquipmentSeriesMasterInfo(401, 1, 3, 2, 11800, 402));
    }

    [Fact(DisplayName = "Master data provider should load curated upgrade items and apply a shifted game date to their releases")]
    public void Test52()
    {
        Given("an April 2022 game date while the actual clock is in December 2026");
        WriteTable("MasterCharacterExpItem", """[{"ReleaseLabel":"release.initial","MasterCharacterExpItemId":1020001,"Value":10,"MaxLimit":99999,"Price":30},{"ReleaseLabel":"release.initial","MasterCharacterExpItemId":9999999,"Value":10,"MaxLimit":99999,"Price":30}]""");
        WriteTable("MasterMemoryGemExpItem", """[{"ReleaseLabel":"release.initial","MasterMemoryGemExpItemId":1030001,"MaxLimit":99999,"Price":0,"Value":0},{"ReleaseLabel":"release.initial","MasterMemoryGemExpItemId":1030002,"MaxLimit":99999,"Price":0,"Value":0},{"ReleaseLabel":"release.initial","MasterMemoryGemExpItemId":1030003,"MaxLimit":99999,"Price":0,"Value":0},{"ReleaseLabel":"release.initial","MasterMemoryGemExpItemId":1030004,"MaxLimit":99999,"Price":0,"Value":0}]""");
        WriteTable("MasterStatusWaterItem", """[{"ReleaseLabel":"release.status_water_start","MasterStatusWaterItemId":1120001,"StatusType":1,"Value":10,"MaxLimit":99999,"Price":0}]""");
        WriteTable("MasterCharacterAwakeItem", """[{"ReleaseLabel":"release.initial","MasterCharacterAwakeItemId":1070001,"Value":1,"MaxLimit":99999,"Price":10}]""");
        var elements = new[] { "Earth", "Wind", "Water", "Fire", "Dark", "Light", "Moon", "Wood" };
        var metals = new[] { "Copper", "Silver", "Gold" };
        var metalRows = Enumerable.Range(0, elements.Length)
            .SelectMany(elementIndex => Enumerable.Range(1, metals.Length)
                .Select(tier => new { ReleaseLabel = "release.initial", MasterManaBoardItemId = 1041000L + elementIndex * 1000 + tier, MaxLimit = 99999, Price = 0, Value = 0 }))
            .Append(new { ReleaseLabel = "release.initial", MasterManaBoardItemId = 1041004L, MaxLimit = 99999, Price = 0, Value = 0 })
            .Append(new { ReleaseLabel = "release.initial", MasterManaBoardItemId = 1049000L, MaxLimit = 99999, Price = 0, Value = 0 });
        WriteTable("MasterManaBoardItem", JsonSerializer.Serialize(metalRows));
        WriteTable("MasterLotteryPointItem", """[{"ReleaseLabel":"release.lottery_202204_release_start","MasterLotteryPointItemId":6007002001,"MasterLotteryShopId":6001002001,"MaxLimit":10000,"AutoExchangeReleaseLabel":"release.lottery_202204_release_point_exchange"}]""");
        WriteTable("MasterRelease", """[{"ReleaseLabel":"release.initial","OpenAt":"","CloseAt":"","IsLocal":false,"Region":15},{"ReleaseLabel":"release.status_water_start","OpenAt":"2022/08/04 6:00:00","CloseAt":"","IsLocal":false,"Region":15},{"ReleaseLabel":"release.lottery_202204_release_start","OpenAt":"2022/04/01 6:00:00","CloseAt":"","IsLocal":false,"Region":15},{"ReleaseLabel":"release.lottery_202204_release_point_exchange","OpenAt":"2022/06/06 6:00:00","CloseAt":"","IsLocal":false,"Region":15}]""");
        var actualNow = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        var calendar = GameCalendar.Showing(new DateOnly(2022, 4, 30), actualNow);

        When("I load the master data for the shifted calendar");
        var provider = new MasterDataProvider(new MasterDataOptions { Directory = _directory }, calendar);

        Then("I expect the release harvest available, future serum unavailable, and only curated upgrade items editable");
        var points = provider.LotteryPointItems.Single();
        points.Release.IsOpenAt(actualNow, GameRegion.Americas).Should().BeTrue();
        points.AutoExchangeRelease!.HasOpenedBy(actualNow, GameRegion.Americas).Should().BeFalse();
        provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(1020001, "Small Experience Tome", "Experience Tomes", 99999, ReleaseWindow.Always));
        provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(1030001, "Echo Seed", "Echo materials", 99999, ReleaseWindow.Always));
        provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(1030002, "Echo Sprout", "Echo materials", 99999, ReleaseWindow.Always));
        provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(1030003, "Echo Bloom", "Echo materials", 99999, ReleaseWindow.Always));
        provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(1070001, "Awakening Orb", "Awakening Orbs", 99999, ReleaseWindow.Always));
        provider.UpgradeItems.Count(item => item.Category == "Elemental materials").Should().Be(24);
        for (var elementIndex = 0; elementIndex < elements.Length; elementIndex++)
        {
            for (var tier = 1; tier <= metals.Length; tier++)
            {
                var id = 1041000L + elementIndex * 1000 + tier;
                provider.UpgradeItems.Should().ContainEquivalentOf(new UpgradeItemMasterInfo(
                    id, $"{metals[tier - 1]} ({elements[elementIndex]})", "Elemental materials", 99999, ReleaseWindow.Always));
            }
        }
        provider.UpgradeItems.Single(item => item.MasterItemId == 1120001).Release.IsOpenAt(actualNow, GameRegion.Americas).Should().BeFalse();
        provider.UpgradeItems.Should().NotContain(item => item.MasterItemId == 9999999);
        provider.UpgradeItems.Should().NotContain(item => item.MasterItemId == 1030004 || item.MasterItemId == 1041004 || item.MasterItemId == 1049000);
    }
}
