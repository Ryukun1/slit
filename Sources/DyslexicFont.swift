import AppKit
import CoreText
import os
import SwiftUI

/// The bundled OpenDyslexic font: registering it, and using it for Slit's own
/// text (the menu-bar panel, Settings and the permission screens) when the
/// OpenDyslexic setting is on.
enum DyslexicFont {
    static let regular = "OpenDyslexic-Regular"
    static let bold = "OpenDyslexic-Bold"

    /// OpenDyslexic is much wider than the system font, so Slit's own text
    /// is set a little smaller to keep fitting its layouts.
    private static let uiScale: CGFloat = 0.85

    private static let log = Logger(
        subsystem: Bundle.main.bundleIdentifier ?? "com.alfonsomulet.slit", category: "fonts"
    )

    /// The face for a weight: bold from semibold up, regular below.
    static func name(for weight: Font.Weight) -> String {
        [.semibold, .bold, .heavy, .black].contains(weight) ? bold : regular
    }

    static func uiSize(_ size: CGFloat) -> CGFloat {
        (size * uiScale).rounded()
    }

    /// Registers both faces the first time it is called.
    static func registerOnce() {
        _ = registration
    }

    private static let registration: Void = {
        for name in [regular, bold] { register(name) }
    }()

    private static func register(_ name: String) {
        guard NSFont(name: name, size: 12) == nil else { return }
        guard let url = ResourceBundle.url(forResource: name, withExtension: "otf"),
              let data = try? Data(contentsOf: url),
              let provider = CGDataProvider(data: data as CFData),
              let font = CGFont(provider) else {
            log.error("Could not load \(name, privacy: .public)")
            return
        }
        var error: Unmanaged<CFError>?
        if !CTFontManagerRegisterGraphicsFont(font, &error) {
            log.error("Could not register \(name, privacy: .public)")
        }
    }

    /// The font for Slit's own text: OpenDyslexic when asked for and
    /// available, otherwise the system font.
    static func ui(size: CGFloat, weight: Font.Weight, dyslexic: Bool) -> Font {
        guard dyslexic else { return .system(size: size, weight: weight) }
        registerOnce()
        let name = name(for: weight)
        guard NSFont(name: name, size: size) != nil else {
            return .system(size: size, weight: weight)
        }
        return .custom(name, fixedSize: uiSize(size))
    }
}

private struct DyslexicUIKey: EnvironmentKey {
    static let defaultValue = false
}

extension EnvironmentValues {
    /// Whether Slit's own text should be set in OpenDyslexic.
    var dyslexicUI: Bool {
        get { self[DyslexicUIKey.self] }
        set { self[DyslexicUIKey.self] = newValue }
    }
}

private struct SlitFontModifier: ViewModifier {
    let size: CGFloat
    let weight: Font.Weight

    @Environment(\.dyslexicUI) private var dyslexic

    func body(content: Content) -> some View {
        content.font(DyslexicFont.ui(size: size, weight: weight, dyslexic: dyslexic))
    }
}

extension View {
    /// Slit's text style: the system font, or OpenDyslexic when that setting
    /// is on (see `dyslexicUI`).
    func slitFont(_ size: CGFloat, _ weight: Font.Weight = .regular) -> some View {
        modifier(SlitFontModifier(size: size, weight: weight))
    }
}

/// Wraps a window's content so its text follows the OpenDyslexic setting,
/// switching live when the setting changes.
struct SlitTextRoot<Content: View>: View {
    @ObservedObject private var settings = AppSettings.shared
    let content: Content

    init(_ content: Content) {
        self.content = content
    }

    var body: some View {
        content.environment(\.dyslexicUI, settings.dyslexicFontEnabled)
    }
}
