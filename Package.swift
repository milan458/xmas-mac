// swift-tools-version:5.10
import PackageDescription

// "CozyApp" is a placeholder name until the owner picks one (see docs/PLAN.md, section 1).
let package = Package(
    name: "CozyApp",
    platforms: [.macOS(.v14)],
    products: [
        .executable(name: "CozyApp", targets: ["CozyApp"]),
    ],
    targets: [
        // Platform-independent snow model: layer presets, flake generation, motion, shader source.
        .target(name: "CozyKit"),
        // The menu bar app: SwiftUI panel, overlay windows, Metal renderer.
        .executableTarget(name: "CozyApp", dependencies: ["CozyKit"], resources: [.copy("Resources/Toys")]),
        .testTarget(name: "CozyKitTests", dependencies: ["CozyKit"]),
    ]
)
