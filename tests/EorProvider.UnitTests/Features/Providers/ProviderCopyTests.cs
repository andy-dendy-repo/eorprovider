using EorProvider.Api.Features.Providers.GetProvider;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ProviderCopyTests
{
    private static readonly DateOnly Checked = new(2026, 11, 1);

    // ---- Lead ----

    [Fact]
    public void Lead_AllFacts_ReadsAsOneAnswer() =>
        ProviderCopy.Lead("Deel", "US", "United States", 599, Checked, 150).ShouldBe(
            "Deel is an Employer of Record provider headquartered in the United States. " +
            "EOR starts at $599 per employee per month (checked 1 Nov 2026) and covers 150 countries.");

    [Fact]
    public void Lead_CountryWithoutArticle_HasNoThe() =>
        ProviderCopy.Lead("Acme", "DE", "Germany", null, null, null).ShouldStartWith("Acme is an Employer of Record provider headquartered in Germany.");

    [Fact]
    public void Lead_NoHeadquarters_OmitsLocation() =>
        ProviderCopy.Lead("Acme", null, null, 599, null, null).ShouldBe(
            "Acme is an Employer of Record provider. EOR starts at $599 per employee per month.");

    [Fact]
    public void Lead_NoPriceWithCoverage_SaysPriceNotPublishedAndSingularCountry() =>
        ProviderCopy.Lead("Acme", null, null, null, null, 1).ShouldBe(
            "Acme is an Employer of Record provider. Its EOR price is not published. It covers 1 country.");

    [Fact]
    public void Lead_NoPriceNoCoverage_SaysPriceNotPublished() =>
        ProviderCopy.Lead("Acme", "", null, null, Checked, null).ShouldBe(
            "Acme is an Employer of Record provider. Its EOR price is not published.");

    // ---- Description ----

    [Fact]
    public void Description_ShortLead_IsTheLead() =>
        ProviderCopy.Description("Deel", "US", "United States", 599, null, 150)
            .ShouldBe(ProviderCopy.Lead("Deel", "US", "United States", 599, null, 150));

    [Fact]
    public void Description_LeadTooLong_DropsHeadquarters()
    {
        const string name = "Acme Workforce";
        ProviderCopy.Lead(name, "US", "United States", 599, Checked, 150).Length.ShouldBeGreaterThan(160); // precondition

        var description = ProviderCopy.Description(name, "US", "United States", 599, Checked, 150);

        description.ShouldBe(ProviderCopy.Lead(name, null, null, 599, Checked, 150));
    }

    [Fact]
    public void Description_StillTooLong_CutsAtWordWithEllipsisWithin160()
    {
        var name = string.Join(' ', Enumerable.Repeat("Global", 30));

        var description = ProviderCopy.Description(name, "US", "United States", 599, Checked, 150);

        description.Length.ShouldBeLessThanOrEqualTo(ProviderCopy.MaxDescriptionLength);
        description.ShouldEndWith("Global…");
    }

    // ---- TrimToWord ----

    [Fact]
    public void TrimToWord_ShortText_ReturnsTextUnchanged() =>
        ProviderCopy.TrimToWord("hello world", 20).ShouldBe("hello world");

    [Fact]
    public void TrimToWord_LongText_CutsAtLastSpaceAndDropsPunctuation() =>
        ProviderCopy.TrimToWord("hello world, again and again", 14).ShouldBe("hello world…");

    [Fact]
    public void TrimToWord_NoSpace_HardCutsToMaxLength() =>
        ProviderCopy.TrimToWord("abcdefghij", 5).ShouldBe("abcd…");

    // ---- Title ----

    [Fact]
    public void Title_ShortName_HasSiteSuffix() =>
        ProviderCopy.Title("Deel", 2026).ShouldBe("Deel EOR pricing and coverage (2026) | EOR Provider");

    [Fact]
    public void Title_LongName_DropsSiteSuffix() =>
        ProviderCopy.Title("Very Long Provider Name Global Holdings", 2026)
            .ShouldBe("Very Long Provider Name Global Holdings EOR pricing and coverage (2026)");

    // ---- Paragraphs ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t\n ")]
    public void Paragraphs_NullOrBlank_ReturnsNone(string? description) =>
        ProviderCopy.Paragraphs(description).ShouldBeEmpty();

    [Fact]
    public void Paragraphs_BlankLineSeparated_SplitsIntoParagraphs() =>
        ProviderCopy.Paragraphs("One.\n\nTwo.\n\nThree.").ShouldBe(["One.", "Two.", "Three."]);

    [Fact]
    public void Paragraphs_SingleLineBreak_StaysInOneParagraph() =>
        ProviderCopy.Paragraphs("One.\nStill one.").ShouldBe(["One.\nStill one."]);

    [Fact]
    public void Paragraphs_CrLf_SplitsLikeLf() =>
        ProviderCopy.Paragraphs("One.\r\n\r\nTwo.").ShouldBe(["One.", "Two."]);

    [Fact]
    public void Paragraphs_WhitespaceOnlyAndRepeatedBlankLines_AreOneBreak() =>
        ProviderCopy.Paragraphs("One.\n  \t \n\n\nTwo.").ShouldBe(["One.", "Two."]);

    [Fact]
    public void Paragraphs_SurroundingWhitespace_IsTrimmedAndEmptyDropped() =>
        ProviderCopy.Paragraphs("\n\n  One.  \n\n   Two.\n\n").ShouldBe(["One.", "Two."]);

    // ---- Faq ----

    [Fact]
    public void Faq_NoFacts_IsEmpty() =>
        ProviderCopy.Faq(Details()).ShouldBeEmpty();

    [Fact]
    public void Faq_Price_AnswersCostWithCheckDate() =>
        ProviderCopy.Faq(Details(basePriceUsd: 1200, checkedOn: Checked)).ShouldHaveSingleItem().ShouldBe(new ProviderFaq(
            "How much does Acme cost?", "Acme publishes an EOR price from $1,200 per employee per month (checked 1 Nov 2026)."));

    [Fact]
    public void Faq_PriceWithoutDate_OmitsCheckDate() =>
        ProviderCopy.Faq(Details(basePriceUsd: 599)).ShouldHaveSingleItem().Answer
            .ShouldBe("Acme publishes an EOR price from $599 per employee per month.");

    [Fact]
    public void Faq_CoverageWithoutOwnedCountries_AnswersCount() =>
        ProviderCopy.Faq(Details(countriesCovered: 1)).ShouldHaveSingleItem().ShouldBe(new ProviderFaq(
            "How many countries does Acme cover?", "Acme says it covers 1 country."));

    [Fact]
    public void Faq_CoverageWithOneOwnedCountry_UsesSingular() =>
        ProviderCopy.Faq(Details(countriesCovered: 150, countries: [new("US", "United States", "OwnedEntity"), new("DE", "Germany", "Partner")]))
            .ShouldHaveSingleItem().Answer
            .ShouldBe("Acme says it covers 150 countries. 1 of the countries it lists is served through its own entity.");

    [Fact]
    public void Faq_CoverageWithManyOwnedCountries_UsesPlural() =>
        ProviderCopy.Faq(Details(countriesCovered: 150, countries: [new("US", "United States", "OwnedEntity"), new("DE", "Germany", "OwnedEntity")]))
            .ShouldHaveSingleItem().Answer
            .ShouldBe("Acme says it covers 150 countries. 2 of the countries it lists are served through its own entities.");

    [Theory]
    [InlineData("OwnedEntities", "Yes. Acme employs workers through its own local entities.")]
    [InlineData("Hybrid", "Partly. Acme uses a mix of its own local entities and partner entities.")]
    [InlineData("Partner", "No. Acme employs workers through partner entities.")]
    [InlineData("Aggregator", "No. Acme works through a network of partner EOR providers.")]
    public void Faq_EntityModel_AnswersOwnedEntities(string model, string answer) =>
        ProviderCopy.Faq(Details(entityModel: model)).ShouldHaveSingleItem()
            .ShouldBe(new ProviderFaq("Does Acme own its local entities?", answer));

    [Fact]
    public void Faq_EntityModelAndOwnedCount_AppendsSingularCount() =>
        ProviderCopy.Faq(Details(entityModel: "OwnedEntities", ownedEntities: 1)).ShouldHaveSingleItem().Answer
            .ShouldBe("Yes. Acme employs workers through its own local entities and reports owned entities in 1 country.");

    [Fact]
    public void Faq_UnknownModelWithOwnedCount_ReportsCountOnly() =>
        ProviderCopy.Faq(Details(ownedEntities: 3)).ShouldHaveSingleItem().Answer
            .ShouldBe("Acme reports owned entities in 3 countries.");

    [Fact]
    public void Faq_DepositChargedWithText_QuotesTextOnce() =>
        ProviderCopy.Faq(Details(terms: [Term("Deposit", "Charged", " One month of salary. ")])).ShouldHaveSingleItem()
            .ShouldBe(new ProviderFaq("Does Acme require a deposit?", "Yes. Acme requires a deposit: One month of salary."));

    [Fact]
    public void Faq_DepositChargedWithoutText_SaysYes() =>
        ProviderCopy.Faq(Details(terms: [Term("Deposit", "Charged", null)])).ShouldHaveSingleItem().Answer
            .ShouldBe("Yes. Acme requires a deposit.");

    [Theory]
    [InlineData("None")]
    [InlineData("NotOffered")]
    public void Faq_NoDeposit_SaysNo(string status) =>
        ProviderCopy.Faq(Details(terms: [Term("Deposit", status, null)])).ShouldHaveSingleItem().Answer
            .ShouldBe("No. Acme states that it does not require a deposit.");

    [Fact]
    public void Faq_DepositNotPublished_HasNoDepositQuestion() =>
        ProviderCopy.Faq(Details(terms: [Term("Deposit", "NotPublished", null), Term("SetupFee", "Charged", "$500")])).ShouldBeEmpty();

    [Fact]
    public void Faq_AllFacts_AsksCostCoverageEntitiesDepositInOrder() =>
        ProviderCopy.Faq(Details(basePriceUsd: 599, countriesCovered: 150, entityModel: "Partner", terms: [Term("Deposit", "None", null)]))
            .Select(f => f.Question)
            .ShouldBe([
                "How much does Acme cost?",
                "How many countries does Acme cover?",
                "Does Acme own its local entities?",
                "Does Acme require a deposit?",
            ]);

    // ---- PriceText ----

    [Fact]
    public void PriceText_AsStated_WinsOverAmount() =>
        ProviderCopy.PriceText(Price(asStated: "From $599/mo billed annually")).ShouldBe("From $599/mo billed annually");

    [Fact]
    public void PriceText_QuoteOnly_SaysQuoteOnly() =>
        ProviderCopy.PriceText(Price(status: "QuoteOnly", amountMinor: null)).ShouldBe("Quote only");

    [Fact]
    public void PriceText_NotDisclosed_SaysNotPublished() =>
        ProviderCopy.PriceText(Price(status: "NotDisclosed")).ShouldBe("Not published");

    [Fact]
    public void PriceText_PublishedWithoutAmount_SaysNotPublished() =>
        ProviderCopy.PriceText(Price(amountMinor: null)).ShouldBe("Not published");

    [Fact]
    public void PriceText_StartingWholeAmount_FormatsWithoutDecimals() =>
        ProviderCopy.PriceText(Price(amountMinor: 100000, isStartingPrice: true)).ShouldBe("From 1,000 USD per employee per month");

    [Fact]
    public void PriceText_FractionalAmount_FormatsTwoDecimals() =>
        ProviderCopy.PriceText(Price(amountMinor: 12345, currency: "EUR")).ShouldBe("123.45 EUR per employee per month");

    [Fact]
    public void PriceText_PerContractorMonth_SaysPerContractor() =>
        ProviderCopy.PriceText(Price(amountMinor: 4900, period: "PerContractorMonth")).ShouldBe("49 USD per contractor per month");

    [Fact]
    public void PriceText_PercentOfPayout_SaysPercent() =>
        ProviderCopy.PriceText(Price(amountMinor: 500, period: "PercentOfPayout", isStartingPrice: true)).ShouldBe("From 5% of payout");

    // ---- labels ----

    [Theory]
    [InlineData("FxMarkup", "FX markup")]
    [InlineData("SetupFee", "Setup fee")]
    [InlineData("LabourLeasingLicence", "Labour leasing licence")]
    [InlineData("SomethingNew", "SomethingNew")]
    public void TermName_Kind_ReturnsLabel(string kind, string label) =>
        ProviderCopy.TermName(kind).ShouldBe(label);

    [Theory]
    [InlineData("NotPublished", "Not published")]
    [InlineData("NotOffered", "Not offered")]
    [InlineData("Other", "Other")]
    public void TermStatus_Status_ReturnsLabel(string status, string label) =>
        ProviderCopy.TermStatus(status).ShouldBe(label);

    [Theory]
    [InlineData("Annual", "Annual")]
    [InlineData("Unknown", "Not published")]
    public void Billing_Value_ReturnsLabel(string billing, string label) =>
        ProviderCopy.Billing(billing).ShouldBe(label);

    [Theory]
    [InlineData("OwnedEntity", "Owned entity")]
    [InlineData("Unknown", "Not published")]
    public void Coverage_Value_ReturnsLabel(string coverage, string label) =>
        ProviderCopy.Coverage(coverage).ShouldBe(label);

    [Theory]
    [InlineData("GB", "United Kingdom", "the United Kingdom")]
    [InlineData("nl", "Netherlands", "the Netherlands")]
    [InlineData("FR", "France", "France")]
    [InlineData("CZ", "Czechia", "Czechia")]
    public void CountryInSentence_CodeAndName_AddsArticleWhereNeeded(string code, string name, string expected) =>
        ProviderCopy.CountryInSentence(code, name).ShouldBe(expected);

    [Fact]
    public void CountryInSentence_Name_IsTakenAsGiven() =>
        ProviderCopy.CountryInSentence("CI", "Côte d’Ivoire").ShouldBe("Côte d’Ivoire");

    [Fact]
    public void Lead_HeadquartersWithoutName_FallsBackToCode() =>
        ProviderCopy.Lead("Acme", "DE", null, null, null, null).ShouldBe("Acme is an Employer of Record provider headquartered in DE. Its EOR price is not published.");

    // ---- helpers ----

    private static ProviderDetails Details(
        int? basePriceUsd = null,
        DateOnly? checkedOn = null,
        int? countriesCovered = null,
        string entityModel = "Unknown",
        int? ownedEntities = null,
        IReadOnlyList<ProviderCountryDetails>? countries = null,
        IReadOnlyList<ProviderTermDetails>? terms = null) =>
        new(
            "acme", "Acme", null, basePriceUsd, checkedOn, null, countriesCovered, null, null, null, entityModel, [], ownedEntities,
            DateTimeOffset.UnixEpoch, [], [], terms ?? [], countries ?? [], [], []);

    private static ProviderTermDetails Term(string kind, string status, string? text) => new(kind, status, text, null, null);

    private static ProviderPriceDetails Price(
        string status = "Published",
        long? amountMinor = 59900,
        string currency = "USD",
        string period = "PerEmployeeMonth",
        bool isStartingPrice = false,
        string? asStated = null) =>
        new("Eor", null, null, null, status, amountMinor, currency, amountMinor, period, "Monthly", isStartingPrice, asStated, null, null);
}
