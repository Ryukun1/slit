import SwiftUI

/// Slit's colours, matching the slit.app web page: warm black, off-white ink
/// and a muted gold accent. Shared by Settings and the menu-bar panel.
enum SlitPalette {
    static let bg = Color(red: 0x0E / 255.0, green: 0x0E / 255.0, blue: 0x10 / 255.0)
    static let bgSoft = Color(red: 0x15 / 255.0, green: 0x15 / 255.0, blue: 0x18 / 255.0)
    /// Raised surfaces such as the panel's cards.
    static let card = Color(red: 0x1A / 255.0, green: 0x1A / 255.0, blue: 0x1E / 255.0)
    static let ink = Color(red: 0xF2 / 255.0, green: 0xEE / 255.0, blue: 0xE6 / 255.0)
    static let inkSoft = Color(red: 0x8A / 255.0, green: 0x86 / 255.0, blue: 0x80 / 255.0)
    static let rule = Color(red: 0x23 / 255.0, green: 0x23 / 255.0, blue: 0x27 / 255.0)
    static let accent = Color(red: 0xC9 / 255.0, green: 0xA9 / 255.0, blue: 0x73 / 255.0)
    /// A permission that is on.
    static let granted = Color(red: 0x7F / 255.0, green: 0xC8 / 255.0, blue: 0x8B / 255.0)

    // Names the permission screens use.
    static var background: Color { bg }
    static var backgroundSoft: Color { bgSoft }
}
