#!/bin/bash
# Renders Sources/LogoView.swift into Resources/AppIcon.icns, the icon Finder,
# the Dock and macOS's dialogs show for Slit.app. Re-run after changing the logo:
#   ./scripts/make_app_icon.sh
# Only needs the Command Line Tools (LogoView uses no SwiftUI macros).
set -euo pipefail
cd "$(dirname "$0")/.."

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

cat > "$WORK/main.swift" <<'SWIFT'
import AppKit
import SwiftUI

// Same proportions as the Dock icon Slit draws at runtime (AppPresence):
// a margin of 26/256 of the canvas around the artwork.
let out = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
let sizes: [(name: String, pixels: Int)] = [
    ("16x16", 16), ("16x16@2x", 32), ("32x32", 32), ("32x32@2x", 64),
    ("128x128", 128), ("128x128@2x", 256), ("256x256", 256), ("256x256@2x", 512),
    ("512x512", 512), ("512x512@2x", 1024),
]
MainActor.assumeIsolated {
    for (name, pixels) in sizes {
        let canvas = CGFloat(pixels)
        let margin = canvas * 26 / 256
        let view = LogoView(size: canvas - margin * 2)
            .padding(margin)
            .frame(width: canvas, height: canvas)
        let renderer = ImageRenderer(content: view)
        renderer.scale = 1
        guard let cg = renderer.cgImage else { fatalError("could not render \(name)") }
        let rep = NSBitmapImageRep(cgImage: cg)
        guard let png = rep.representation(using: .png, properties: [:]) else { fatalError("png \(name)") }
        try! png.write(to: out.appendingPathComponent("icon_\(name).png"))
    }
}
SWIFT

mkdir -p "$WORK/AppIcon.iconset"
swiftc -O -o "$WORK/render" Sources/LogoView.swift "$WORK/main.swift"
"$WORK/render" "$WORK/AppIcon.iconset"
iconutil -c icns "$WORK/AppIcon.iconset" -o Resources/AppIcon.icns
echo "Wrote Resources/AppIcon.icns"
