# SkyDrift for Windows

The plan is `docs/WINDOWS.md`. This folder holds the Windows code:

- `CozyKit/` is the C# twin of `Sources/CozyKit`. It holds the same logic and no Windows API, so it can be tested anywhere.
- `CozyKit.Tests/` is the twin of `Tests/CozyKitTests`.
- `SkyDrift/` is the Windows app: the tray icon, a click-through overlay on each monitor, and the snow
  drawn with Direct3D 11. It builds on any OS and runs on Windows 10 (version 1903 or later) and Windows 11.
  `SkyDrift.exe --render-test <folder>` draws snow frames offscreen and saves them as PNGs, and CI uploads
  them.

Build and test with the .NET 10 SDK, on any OS:

```bash
dotnet test Windows/SkyDrift.slnx
```

GitHub Actions runs the same tests on Windows (`.github/workflows/windows.yml`).

## Keeping the twins in step

Each Swift file has a C# file with the same name, and each C# file names its Swift twin in its first line.
When a change lands in a Swift file in `Sources/CozyKit`, make the same change in its C# twin, and port its
tests too.

## Translation rules

The goal is a translation that can be read side by side with the Swift, not idiomatic C#.

- **Names.** Keep every Swift name as it is: types, members, enum cases and parameter labels in the method
  name's place (`pickUp(base:)` becomes `pickUp(Double2 @base)`). Lower-case members are deliberate, and the
  warnings for them are switched off. Escape C# keywords with `@` (`@base`, `@default`, `@fixed`, `@params`).
- **Namespace.** Everything is in `namespace CozyKit;`.
- **Access.** Swift `public` becomes C# `public`; Swift internal (no modifier) becomes `internal`, and the
  tests can see it; `private` and `fileprivate` become `private`, or `internal` when another file needs the
  member.
- **Numbers.**
  - Swift `Double` is `double`, `Float` is `float` and `Int` is `int`. Use `long` when the values can pass
    2³¹, such as seeds, hashes and times in nanoseconds. `UInt64` is `ulong`.
  - `&+` and `&*` are C#'s default unchecked arithmetic.
  - `.rounded()` must be `SwiftMath.rounded` (`x.rounded()`), because C#'s `Math.Round` rounds halves to even.
  - `.truncatingRemainder(dividingBy:)` is `%`.
  - `Int(x)` truncates, which is `(int)x`.
  - `min` and `max` are `Math.Min` and `Math.Max`.
  - `.squareRoot()` is `Math.Sqrt`.
- **Vectors.**
  - `SIMD2<Double>` is `Double2`, `SIMD2<Float>` is `Float2`, `SIMD4<Float>` is `Float4`, and so on
    (`Foundation/Simd.cs`). They keep the lowercase lanes `.x .y .z .w`, the operators, `repeating`, `zero`
    and `sum()`.
  - `SIMD2(a, b)` is `new Double2(a, b)`.
  - `SIMD2<Float>(v)` is `v.toFloat()`.
- **Pi.** `Double.pi` is `Math.PI`, but Swift's `Float.pi` is one bit below `MathF.PI`: use `SwiftMath.floatPi`.
- **Rects.** `CGRect` is `Rect` (`Foundation/Rect.cs`), with the same members.
- **Randomness.**
  - Use `SwiftRandom` (`Foundation/Random.cs`). It reproduces Swift's algorithms bit for bit, so a seed gives the same
    fox on both platforms. `Double.random(in: a...b, using: &rng)` is
    `SwiftRandom.random(R.closed(a, b), ref rng)`, and `a..<b` is `R.halfOpen(a, b)`.
  - Keep the range kind and the literal types exact: `R.closed(1.0, 3.0)` for a `Double`, and
    `R.closed(1f, 3f)` for a `Float`.
  - `SplitMix64` is in `Foundation/Random.cs`.
- **Ranges.** A stored `ClosedRange<Float>` is `ClosedRange<float>`, and `Range<Int>` is `HalfOpenRange<int>`.
- **Structs.**
  - A Swift struct that is plain data (a value, a config or a result) becomes a C# `struct`. Use `record struct`
    when it is `Equatable` and holds no arrays.
  - A Swift struct that is a system with `mutating` methods and collections inside (the fox, the snowball
    system, the tree) becomes a `sealed class`. Where the Swift copies one on purpose (`var copy = self`), give
    the class a `copy()` method and call it there.
  - Watch for copies of arrays: Swift arrays and dictionaries are values. `var list = other.list` followed by a
    mutation needs `new List<T>(other.list)` in C#.
- **Enums.**
  - A plain enum becomes a C# `enum` with the same case names.
  - Computed properties and methods on it become C# 14 extension members in a `static class <Name>Extensions`
    (`extension(Wear w) { public Slot slot => ...; }`), so `wear.slot` reads the same.
  - `String` raw values become an extension `rawValue` property and a static `<Name>Extensions.from(string)` that
    returns `null` for unknown text. `CaseIterable` becomes `allCases`.
  - An enum with associated values becomes an `abstract record` with one nested `sealed record` per case. The
    case names are PascalCase (`State.Flying(Double2 position, Double2 velocity, bool tumbling)`), and a case
    with no payload also gets a static instance with the Swift name (`State.standing`).
  - `switch` with `case .flying(let p, let v, _)` becomes a C# `switch` with type patterns.
- **Optionals.** `T?` stays `T?` (nullable is on). `if let x = y` becomes `if (y is { } x)`, and `guard let`
  becomes an early return.
- **Collections.** `[T]` is `List<T>`, `[K: V]` is `Dictionary<K, V>` and `Set<T>` is `HashSet<T>`.
  Mutating a struct element in place (`list[i].x = 1`) needs `CollectionsMarshal.AsSpan(list)[i].x = 1`, or a
  copy-change-store. Keep Swift's array method names where LINQ has the same thing (`Where` is `filter`, and so
  on). Order matters wherever the Swift sorts or picks the first match.
- **Codable.** Use `System.Text.Json`, keep the Swift JSON keys, and keep loading tolerant: a failure returns `nil`.
- **Dates.** `Date` is `DateTime` in UTC, and a `TimeInterval` is a `double` of seconds. Swift's
  `Calendar` becomes a `TimeZoneInfo` (Gregorian calendar assumed).
- **Shaders.** The Metal source strings are not translated here. The GPU structs (`FlakeInstance`,
  `SnowUniforms`, `SpriteUniforms`, `PileVertex` and the others) are, with `[StructLayout(LayoutKind.Sequential)]`,
  and their size tests carry over. Direct3D's HLSL comes in step 2.
- **Tests.**
  - Each `func testX()` becomes `[Fact] public void testX()` in a class with the same name.
  - The assertions keep XCTest's names (`XCTAssertEqual`, `XCTAssertNil` and the others, in
    `CozyKit.Tests/XCT.cs`), so test bodies translate line for line.
  - Tests that need Metal become `[Fact(Skip = "Metal: see step 2")]` with the body left out.
  - Never weaken an assertion to make a test pass. If a translated test fails, the translation is wrong.
