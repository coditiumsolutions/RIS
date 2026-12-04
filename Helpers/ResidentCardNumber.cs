using System.Globalization;
using System.Text.RegularExpressions;
using ResidentPortal.Models;

namespace ResidentPortal.Helpers;

/// <summary>
/// Card number format and print-time assignment for resident ID cards.
/// Primary cards use the Customer ID. Family cards use {CustomerID}-F01, -F02, ...
/// Easy to change later per client without touching the print template.
/// </summary>
public static class ResidentCardNumber
{
    public static string ForPrimary(string? customerId)
    {
        var value = customerId?.Trim();
        return string.IsNullOrEmpty(value) ? "UNASSIGNED" : value;
    }

    public static string ForFamily(string? customerId, int sequence)
    {
        if (sequence < 1)
            throw new ArgumentOutOfRangeException(nameof(sequence), "Sequence must be 1 or greater.");

        return $"{ForPrimary(customerId)}-F{sequence.ToString("00", CultureInfo.InvariantCulture)}";
    }

    public static int ParseFamilySequence(string? customerId, string? cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber))
            return 0;

        var prefix = ForPrimary(customerId) + "-F";
        var value = cardNumber.Trim();
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return 0;

        var suffix = value[prefix.Length..];
        return int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
            ? n
            : 0;
    }

    public static string NextFamily(string? customerId, IEnumerable<string?> existingCardNumbers)
    {
        var max = 0;
        foreach (var number in existingCardNumbers)
        {
            var sequence = ParseFamilySequence(customerId, number);
            if (sequence > max)
                max = sequence;
        }

        return ForFamily(customerId, max + 1);
    }

    /// <summary>
    /// Assigns a card number and issue date when the number is missing.
    /// Existing numbers are left unchanged (idempotent). Returns true if the member was changed.
    /// </summary>
    public static bool EnsureFamilyAssigned(
        ResidentFamilyMember member,
        string? customerId,
        IEnumerable<string?> existingCardNumbers,
        DateOnly today)
    {
        if (!string.IsNullOrWhiteSpace(member.CardNumber))
            return false;

        member.CardNumber = NextFamily(customerId, existingCardNumbers);
        member.CardIssuedAt ??= today;
        member.UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "?";

        var parts = Regex.Split(name.Trim(), @"\s+")
            .Where(p => p.Length > 0 && char.IsLetterOrDigit(p[0]))
            .ToArray();

        if (parts.Length == 0)
            return "?";

        if (parts.Length == 1)
        {
            var word = parts[0];
            return word.Length == 1
                ? char.ToUpperInvariant(word[0]).ToString()
                : string.Concat(char.ToUpperInvariant(word[0]), char.ToUpperInvariant(word[1]));
        }

        return string.Concat(
            char.ToUpperInvariant(parts[0][0]),
            char.ToUpperInvariant(parts[^1][0]));
    }

    public static string FormatLocation(string? unitNo, string? tower, string? block)
    {
        var parts = new List<string>(3);

        if (!string.IsNullOrWhiteSpace(unitNo))
            parts.Add(unitNo.Trim());

        if (!string.IsNullOrWhiteSpace(tower))
            parts.Add(TowerDisplay.Format(tower.Trim()));

        if (!string.IsNullOrWhiteSpace(block))
        {
            var value = block.Trim();
            parts.Add(value.StartsWith("Block", StringComparison.OrdinalIgnoreCase)
                ? value
                : "Block " + value);
        }

        return parts.Count == 0 ? "—" : string.Join("  ·  ", parts);
    }

    public static string RoleLabel(bool isPrimary, string? relationship, string? residentName)
    {
        if (isPrimary)
            return "Resident";

        if (string.IsNullOrWhiteSpace(relationship)
            || string.Equals(relationship, FamilyRelationships.Other, StringComparison.OrdinalIgnoreCase))
        {
            return "Family Member";
        }

        var head = residentName?.Trim();
        return string.IsNullOrEmpty(head)
            ? relationship.Trim()
            : $"{relationship.Trim()} of {head}";
    }

    public static string QrPayload(string cardNumber, string customerId) =>
        $"RIS|{cardNumber}|{customerId}";
}
