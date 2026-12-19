// Twin of Sources/CozyKit/Licence.swift
using System.Text.Json.Serialization;

namespace CozyKit;

/// SkyDrift's licences, sold through Dodo Payments (docs/RELEASE_PLAN.md, section 2): Personal for
/// 2 Macs and the Family Pack for up to 6. Dodo counts the Macs; this decides which keys are ours, when
/// to check a key again, and how long a Mac can stay offline.
[JsonConverter(typeof(JsonStringEnumConverter<LicencePlan>))]
public enum LicencePlan { personal, family }

public static class LicencePlanExtensions
{
    extension(LicencePlan p)
    {
        public string rawValue => p switch
        {
            LicencePlan.personal => "personal",
            LicencePlan.family => "family",
            _ => throw new ArgumentOutOfRangeException(nameof(p)),
        };

        public string title => p switch
        {
            LicencePlan.personal => "Personal",
            LicencePlan.family => "Family Pack",
            _ => throw new ArgumentOutOfRangeException(nameof(p)),
        };

        public int macs => p switch
        {
            LicencePlan.personal => 2,
            LicencePlan.family => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(p)),
        };

        /// The price shown in the app, as in Dodo and on the site (owner, 17 Dec 2026). Dodo's checkout
        /// shows the buyer's own currency and tax.
        public string price => p switch
        {
            LicencePlan.personal => "$9.99",
            LicencePlan.family => "$19.99",
            _ => throw new ArgumentOutOfRangeException(nameof(p)),
        };
    }

    extension(LicencePlan)
    {
        public static IReadOnlyList<LicencePlan> allCases => [LicencePlan.personal, LicencePlan.family];
    }

    public static LicencePlan? from(string raw) => raw switch
    {
        "personal" => LicencePlan.personal,
        "family" => LicencePlan.family,
        _ => null,
    };
}

/// Which Dodo server and products a build uses. Test-mode keys only work against the test server, so
/// the two are never mixed. The mode is set per build (SDLicenceMode in Info.plist, from bundle.sh).
public enum LicenceMode { test, live }

public static class LicenceModeExtensions
{
    extension(LicenceMode m)
    {
        public string rawValue => m == LicenceMode.test ? "test" : "live";

        public Uri server => m switch
        {
            LicenceMode.test => new Uri("https://test.dodopayments.com"),
            _ => new Uri("https://live.dodopayments.com"),
        };

        /// SkyDrift's products in this mode. A key for any other product of the same Dodo business (another
        /// app) is refused.
        public Dictionary<string, LicencePlan> products => m switch
        {
            LicenceMode.test => new()
            {
                ["pdt_0Nu0Z7eOD01UIhPcVsqR8"] = LicencePlan.personal,
                ["pdt_0Nu0Z7iEDpKAxc4sCWdti"] = LicencePlan.family,
            },
            _ => new()
            {
                ["pdt_0Nu3uEIG4IaBDBlscnsF0"] = LicencePlan.personal,
                ["pdt_0Nu3uEEN53MWUJ5Qkht3J"] = LicencePlan.family,
            },
        };

        public LicencePlan? plan(string forProduct) =>
            m.products.TryGetValue(forProduct, out var plan) ? plan : null;

        /// A Dodo checkout link for a plan, opened from the app. `ref` is stored on the order as metadata so
        /// sales can be counted by where they came from ("app-trial", "app").
        public Uri checkoutURL(LicencePlan plan, string @ref)
        {
            var product = m.products.First(e => e.Value == plan).Key;
            var host = m == LicenceMode.live ? "checkout.dodopayments.com" : "test.checkout.dodopayments.com";
            var query = string.Join("&", new (string name, string value)[]
            {
                ("quantity", "1"),
                ("redirect_url", "https://skydriftmac.app/thanks"),
                ("metadata_ref", @ref),
            }.Select(q => $"{queryEscape(q.name)}={queryEscape(q.value)}"));
            return new Uri($"https://{host}/buy/{product}?{query}");
        }
    }

    public static LicenceMode? from(string raw) => raw switch
    {
        "test" => LicenceMode.test,
        "live" => LicenceMode.live,
        _ => null,
    };

    // URLComponents' query escaping: everything in `urlQueryAllowed` stays as it is.
    static string queryEscape(string s)
    {
        const string allowed = "-._~!$&'()*+,;=:@/?";
        var sb = new System.Text.StringBuilder();
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(s))
        {
            var c = (char)b;
            if (b < 0x80 && (char.IsAsciiLetterOrDigit(c) || allowed.Contains(c))) sb.Append(c);
            else sb.Append('%').Append(b.ToString("X2"));
        }
        return sb.ToString();
    }
}

/// A key activated on this Mac.
public record struct LicenceRecord
{
    public string key { get; set; }
    public string instanceID { get; set; }
    public string productID { get; set; }
    public LicencePlan plan { get; set; }
    public string? customerEmail { get; set; }
    public DateTime activatedAt { get; set; }
    /// Last time Dodo said the key is valid for this Mac.
    public DateTime lastValidated { get; set; }

    [JsonConstructor]
    public LicenceRecord(string key, string instanceID, string productID, LicencePlan plan, string? customerEmail,
                         DateTime activatedAt, DateTime lastValidated)
    {
        this.key = key;
        this.instanceID = instanceID;
        this.productID = productID;
        this.plan = plan;
        this.customerEmail = customerEmail;
        this.activatedAt = activatedAt;
        this.lastValidated = lastValidated;
    }

    /// The end of the key, for Settings: "…3F43".
    [JsonIgnore]
    public readonly string shortKey => "…" + (key.Length > 4 ? key[^4..] : key).ToUpperInvariant();
}

public static class LicencePolicy
{
    /// How often the key is checked with Dodo.
    public const double checkEvery = 7 * 24 * 3600;
    /// How long a Mac that cannot reach Dodo keeps working after the last good check.
    public const double offlineGrace = 30 * 24 * 3600;
    /// Clock slack: a last check a little in the future (clocks differ) is fine; far in the future is not.
    internal const double futureSlack = 24 * 3600;

    // CharacterSet.whitespacesAndNewlines plus the quotes and brackets people paste around a key.
    const string trimmed = "\"'“”‘’<>";

    /// The key as pasted: spaces, line breaks and quotes around it removed.
    public static string normalise(string text)
    {
        bool trim(char c) => char.IsWhiteSpace(c) || trimmed.Contains(c);
        int start = 0, end = text.Length;
        while (start < end && trim(text[start])) start++;
        while (end > start && trim(text[end - 1])) end--;
        return text[start..end];
    }

    /// Dodo keys look like a UUID: 8-4-4-4-12 letters and digits.
    public static bool looksLikeKey(string text)
    {
        var parts = normalise(text).Split('-');
        if (!parts.Select(p => p.Length).SequenceEqual([8, 4, 4, 4, 12])) return false;
        return parts.All(p => p.All(char.IsAsciiLetterOrDigit));
    }

    /// True when it is time to ask Dodo again.
    public static bool needsCheck(LicenceRecord record, DateTime now)
    {
        var age = (now - record.lastValidated).TotalSeconds;
        return age >= checkEvery || age < -futureSlack;
    }

    /// True while the app may run on this record without a fresh check.
    public static bool isUsable(LicenceRecord record, DateTime now)
    {
        var age = (now - record.lastValidated).TotalSeconds;
        return age < offlineGrace && age >= -futureSlack;
    }

    /// Days left before an offline Mac must check in, for the panel's warning.
    public static int daysLeft(LicenceRecord record, DateTime now)
    {
        var left = offlineGrace - (now - record.lastValidated).TotalSeconds;
        return Math.Max(0, (int)Math.Floor(left / 86400));
    }
}

/// Dodo's answers, decoded (the public licence endpoints: activate, validate, deactivate).
/// Decode with `System.Text.Json.JsonSerializer.Deserialize<DodoLicenceAPI.Activation>(json)`.
public static class DodoLicenceAPI
{
    public sealed record Activation(
        [property: JsonRequired] string id,
        string? license_key_id,
        string? name,
        Activation.Product? product,
        Activation.Customer? customer)
    {
        public sealed record Product([property: JsonRequired] string product_id, string? name);
        public sealed record Customer(string? email);
    }

    public sealed record Validation([property: JsonRequired] bool valid);

    public sealed record Failure(string? code, string? message);

    /// What to tell the user when activation fails.
    public static string message(int status, Failure? failure)
    {
        switch (failure?.code)
        {
            case "LICENSE_KEY_LIMIT_REACHED":
                return "This key is already in use on all the Macs it covers. Deactivate it on one of them (Settings > Licence), or write to us.";
            case "NOT_FOUND":
                return "That key wasn't found. Check it against the one Dodo Payments showed you.";
        }
        return status switch
        {
            404 => "That key wasn't found. Check it against the one Dodo Payments showed you.",
            422 or 400 => failure?.message ?? "That key can't be activated.",
            429 => "Too many tries. Wait a minute and try again.",
            >= 500 and <= 599 => "The licence server is having trouble. Try again in a few minutes.",
            _ => failure?.message ?? $"Couldn't activate the key (error {status}).",
        };
    }
}
