using System.Runtime.CompilerServices;

namespace CozyKit.Tests;

/// XCTest's assertions on top of xUnit, so the Swift tests translate line for line.
/// Argument order is XCTest's (actual first); only the failure messages care.
public static class XCT
{
    public static void XCTAssert(bool condition, string message = "") => Assert.True(condition, message);
    public static void XCTAssertTrue(bool condition, string message = "") => Assert.True(condition, message);
    public static void XCTAssertFalse(bool condition, string message = "") => Assert.False(condition, message);
    public static void XCTAssertTrue(bool? condition, string message = "") => Assert.True(condition == true, message);
    public static void XCTAssertFalse(bool? condition, string message = "") => Assert.True(condition == false, message);

    public static void XCTAssertEqual<T>(T actual, T expected, string message = "")
    {
        if (!same(actual, expected))
            Assert.Fail($"XCTAssertEqual failed: ({show(actual)}) is not equal to ({show(expected)}). {message}");
    }

    /// A list against an array literal, as Swift's `XCTAssertEqual(list, [1, 2])`.
    public static void XCTAssertEqual(System.Collections.IEnumerable? actual, System.Collections.IEnumerable? expected, string message = "")
    {
        if (!same(actual, expected))
            Assert.Fail($"XCTAssertEqual failed: ({show(actual)}) is not equal to ({show(expected)}). {message}");
    }

    // Swift compares arrays, sets and dictionaries by value; so does this.
    static bool same(object? a, object? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a is string || b is string) return Equals(a, b);
        if (a is System.Collections.IDictionary da && b is System.Collections.IDictionary db)
        {
            if (da.Count != db.Count) return false;
            foreach (System.Collections.DictionaryEntry e in da)
                if (!db.Contains(e.Key) || !same(e.Value, db[e.Key])) return false;
            return true;
        }
        if (a.GetType().IsGenericType && a.GetType().GetGenericTypeDefinition() == typeof(HashSet<>))
            return ((System.Collections.IEnumerable)a).Cast<object?>().ToHashSet().SetEquals(((System.Collections.IEnumerable)b).Cast<object?>());
        if (a is System.Collections.IEnumerable ea && b is System.Collections.IEnumerable eb)
        {
            var la = ea.Cast<object?>().ToList(); var lb = eb.Cast<object?>().ToList();
            return la.Count == lb.Count && la.Zip(lb).All(p => same(p.First, p.Second));
        }
        return Equals(a, b);
    }

    static string show(object? v) => v switch
    {
        null => "nil",
        string s => s,
        System.Collections.IEnumerable e => "[" + string.Join(", ", e.Cast<object?>().Select(show)) + "]",
        _ => v.ToString() ?? "",
    };

    public static void XCTAssertEqual(double actual, double expected, double accuracy, string message = "")
    {
        if (!(Math.Abs(actual - expected) <= accuracy))
            Assert.Fail($"XCTAssertEqual failed: ({actual}) is not equal to ({expected}) +/- ({accuracy}). {message}");
    }

    public static void XCTAssertEqual(double? actual, double expected, double accuracy, string message = "")
    {
        if (actual is not double a) { Assert.Fail($"XCTAssertEqual failed: (nil) is not equal to ({expected}). {message}"); return; }
        XCTAssertEqual(a, expected, accuracy, message);
    }

    public static void XCTAssertEqual(float actual, float expected, float accuracy, string message = "")
        => XCTAssertEqual((double)actual, expected, accuracy, message);

    public static void XCTAssertNotEqual<T>(T actual, T expected, string message = "")
    {
        if (same(actual, expected))
            Assert.Fail($"XCTAssertNotEqual failed: ({actual}) is equal to ({expected}). {message}");
    }

    public static void XCTAssertNil(object? value, string message = "")
    {
        if (value is not null) Assert.Fail($"XCTAssertNil failed: \"{value}\". {message}");
    }

    public static void XCTAssertNotNil(object? value, string message = "")
    {
        if (value is null) Assert.Fail($"XCTAssertNotNil failed. {message}");
    }

    public static void XCTAssertGreaterThan<T>(T a, T b, string message = "") where T : IComparable<T>
    { if (!(a.CompareTo(b) > 0)) Assert.Fail($"XCTAssertGreaterThan failed: ({a}) is not greater than ({b}). {message}"); }
    public static void XCTAssertGreaterThanOrEqual<T>(T a, T b, string message = "") where T : IComparable<T>
    { if (!(a.CompareTo(b) >= 0)) Assert.Fail($"XCTAssertGreaterThanOrEqual failed: ({a}) is less than ({b}). {message}"); }
    public static void XCTAssertLessThan<T>(T a, T b, string message = "") where T : IComparable<T>
    { if (!(a.CompareTo(b) < 0)) Assert.Fail($"XCTAssertLessThan failed: ({a}) is not less than ({b}). {message}"); }
    public static void XCTAssertLessThanOrEqual<T>(T a, T b, string message = "") where T : IComparable<T>
    { if (!(a.CompareTo(b) <= 0)) Assert.Fail($"XCTAssertLessThanOrEqual failed: ({a}) is greater than ({b}). {message}"); }

    // Optional numbers, as Swift compares `Double?` against `Double`. A nil fails.
    public static void XCTAssertGreaterThan(double? a, double b, string message = "")
    { if (!(a is double v && v > b)) Assert.Fail($"XCTAssertGreaterThan failed: ({a?.ToString() ?? "nil"}) is not greater than ({b}). {message}"); }
    public static void XCTAssertLessThan(double? a, double b, string message = "")
    { if (!(a is double v && v < b)) Assert.Fail($"XCTAssertLessThan failed: ({a?.ToString() ?? "nil"}) is not less than ({b}). {message}"); }

    public static void XCTFail(string message = "") => Assert.Fail(message);

    /// `try XCTUnwrap(x)`.
    public static T XCTUnwrap<T>(T? value, string message = "") where T : class
    {
        if (value is null) Assert.Fail($"XCTUnwrap failed: expected non-nil value. {message}");
        return value!;
    }

    public static T XCTUnwrap<T>(T? value, string message = "", [CallerMemberName] string _ = "") where T : struct
    {
        if (value is null) Assert.Fail($"XCTUnwrap failed: expected non-nil value. {message}");
        return value!.Value;
    }
}
