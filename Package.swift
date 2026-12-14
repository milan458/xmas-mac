// swift-tools-version:5.10
import PackageDescription

// The product is SkyDrift (bundle id app.skydriftmac.skydrift, set in scripts/bundle.sh). The Swift
// targets keep their internal names: CozyKit, CozyApp (the app) and CozySaver.
let package = Package(
    name: "CozyApp",
    platforms: [.macOS(.v14)],
    products: [
        .executable(name: "CozyApp", targets: ["CozyApp"]),
        // The screen saver; scripts/bundle.sh wraps it in SkyDrift.saver inside the app.
        .library(name: "CozySaver", type: .dynamic, targets: ["CozySaver"]),
    ],
    dependencies: [
        // Updates (docs/RELEASE_PLAN.md, section 3). scripts/bundle.sh copies Sparkle.framework into the app.
        .package(url: "https://github.com/sparkle-project/Sparkle", from: "2.6.0"),
    ],
    targets: [
        // Platform-independent snow model: layer presets, flake generation, motion, shader source.
        .target(name: "CozyKit"),
        // The menu bar app: SwiftUI panel, overlay windows, Metal renderer.
        .executableTarget(name: "CozyApp", dependencies: ["CozyKit", .product(name: "Sparkle", package: "Sparkle")], resources: [.copy("Resources/Toys")]),
        // Screen saver: the same snow over a night sky.
        .target(name: "CozySaver", dependencies: ["CozyKit"]),
        .testTarget(name: "CozyKitTests", dependencies: ["CozyKit"]),
    ]
)
