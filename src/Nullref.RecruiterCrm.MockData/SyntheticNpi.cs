namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// Ten-digit identifiers that look like NPIs and pass the NPI check (a Luhn check over the card-issuer prefix 80840 plus the first
/// nine digits). They are <b>synthetic</b>: a generated number may coincide with a real provider's NPI, which is harmless in a demo
/// database but means a seeded prospect must never be pushed anywhere that matches on NPI.
/// </summary>
public static class SyntheticNpi
{
    /// <summary>The NPI for a serial number: a leading 1 (an individual provider), eight digits of the serial, then the check digit.</summary>
    public static string Create(long serial)
    {
        var nine = "1" + (Math.Abs(serial) % 100_000_000L).ToString("D8");
        return nine + CheckDigit(nine);
    }

    /// <summary>The check digit for the first nine digits: Luhn over <c>80840</c> + the nine digits.</summary>
    public static char CheckDigit(string nineDigits)
    {
        var payload = "80840" + nineDigits;
        var sum = 0;
        var doubled = true; // the digit next to the check digit is doubled
        for (var i = payload.Length - 1; i >= 0; i--)
        {
            var digit = payload[i] - '0';
            if (doubled)
            {
                digit *= 2;
                if (digit > 9)
                    digit -= 9;
            }

            sum += digit;
            doubled = !doubled;
        }

        return (char)('0' + (10 - sum % 10) % 10);
    }

    public static bool IsValid(string? npi)
        => npi is { Length: 10 }
           && npi.All(char.IsAsciiDigit)
           && CheckDigit(npi[..9]) == npi[9];
}
