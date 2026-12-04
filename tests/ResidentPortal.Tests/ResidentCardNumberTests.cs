using ResidentPortal.Helpers;
using ResidentPortal.Models;

namespace ResidentPortal.Tests;

public class ResidentCardNumberTests
{
    [Theory]
    [InlineData("A-101", "A-101")]
    [InlineData("  A101  ", "A101")]
    [InlineData("", "UNASSIGNED")]
    [InlineData(null, "UNASSIGNED")]
    public void ForPrimary_UsesCustomerId(string? customerId, string expected)
    {
        Assert.Equal(expected, ResidentCardNumber.ForPrimary(customerId));
    }

    [Fact]
    public void ForFamily_PadsSequence()
    {
        Assert.Equal("A-101-F01", ResidentCardNumber.ForFamily("A-101", 1));
        Assert.Equal("A-101-F12", ResidentCardNumber.ForFamily("A-101", 12));
        Assert.Equal("A-101-F100", ResidentCardNumber.ForFamily("A-101", 100));
    }

    [Fact]
    public void NextFamily_StartsAtOne_WhenNoneExist()
    {
        Assert.Equal("A-101-F01", ResidentCardNumber.NextFamily("A-101", Array.Empty<string?>()));
    }

    [Fact]
    public void NextFamily_IncrementsHighestMatchingNumber()
    {
        var existing = new[] { "A-101-F01", "A-101-F03", "OTHER-F09", "A-101" };
        Assert.Equal("A-101-F04", ResidentCardNumber.NextFamily("A-101", existing));
    }

    [Fact]
    public void EnsureFamilyAssigned_IsIdempotentWhenNumberExists()
    {
        var member = new ResidentFamilyMember
        {
            CardNumber = "A-101-F02",
            CardIssuedAt = new DateOnly(2026, 1, 15)
        };
        var changed = ResidentCardNumber.EnsureFamilyAssigned(
            member, "A-101", new[] { "A-101-F01" }, new DateOnly(2026, 12, 4));

        Assert.False(changed);
        Assert.Equal("A-101-F02", member.CardNumber);
        Assert.Equal(new DateOnly(2026, 1, 15), member.CardIssuedAt);
    }

    [Fact]
    public void EnsureFamilyAssigned_SetsNumberAndIssueDateWhenMissing()
    {
        var member = new ResidentFamilyMember();
        var today = new DateOnly(2026, 12, 4);
        var changed = ResidentCardNumber.EnsureFamilyAssigned(
            member, "A-101", new[] { "A-101-F01" }, today);

        Assert.True(changed);
        Assert.Equal("A-101-F02", member.CardNumber);
        Assert.Equal(today, member.CardIssuedAt);
    }

    [Theory]
    [InlineData("Ahmed Khan", "AK")]
    [InlineData("Fatima", "FA")]
    [InlineData("  maryam  bibi  ", "MB")]
    [InlineData("", "?")]
    [InlineData(null, "?")]
    public void Initials_UsesFirstAndLastName(string? name, string expected)
    {
        Assert.Equal(expected, ResidentCardNumber.Initials(name));
    }

    [Fact]
    public void RoleLabel_DescribesPrimaryAndFamily()
    {
        Assert.Equal("Resident", ResidentCardNumber.RoleLabel(true, null, "Ahmed Khan"));
        Assert.Equal("Son of Ahmed Khan", ResidentCardNumber.RoleLabel(false, "Son", "Ahmed Khan"));
        Assert.Equal("Family Member", ResidentCardNumber.RoleLabel(false, "Other", "Ahmed Khan"));
    }

    [Fact]
    public void FormatLocation_JoinsUnitTowerAndBlock()
    {
        Assert.Equal("A-101  ·  Tower A  ·  Block 1", ResidentCardNumber.FormatLocation("A-101", "Tower A", "1"));
        Assert.Equal("A-101", ResidentCardNumber.FormatLocation("A-101", null, null));
        Assert.Equal("—", ResidentCardNumber.FormatLocation(null, null, null));
    }

    [Fact]
    public void QrPayload_IncludesCardNumberAndCustomerId()
    {
        Assert.Equal("RIS|A-101-F01|A-101", ResidentCardNumber.QrPayload("A-101-F01", "A-101"));
    }
}
