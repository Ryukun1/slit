/// The tabs across the top of the Settings window.
enum SettingsTab: String, CaseIterable, Identifiable {
    case overlay, reading, selection, font, shortcuts, updates, about

    var id: String { rawValue }

    var title: String {
        switch self {
        case .overlay: "Overlay"
        case .reading: "Reading"
        case .selection: "Selection"
        case .font: "Font"
        case .shortcuts: "Shortcuts"
        case .updates: "Updates"
        case .about: "About"
        }
    }

    /// SF Symbol shown in the tab.
    var symbol: String {
        switch self {
        case .overlay: "circle.lefthalf.filled"
        case .reading: "text.alignleft"
        case .selection: "rectangle.dashed"
        case .font: "textformat"
        case .shortcuts: "command"
        case .updates: "arrow.down.circle"
        case .about: "info.circle"
        }
    }
}
