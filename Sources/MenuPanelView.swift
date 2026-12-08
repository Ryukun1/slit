import SwiftUI

/// What the menu-bar panel's buttons do; the app delegate fills these in.
struct MenuPanelActions {
    var openSettings: () -> Void
    var openPermissions: () -> Void
    var checkForUpdates: () -> Void
    var quit: () -> Void
}

/// The panel that drops down from Slit's menu-bar icon.
///
/// Built from standard macOS pieces (the popover's own translucent
/// background, a segmented picker, switches, sliders and menu-style rows) so
/// it sits in the menu bar like a system menu rather than a custom app.
struct MenuPanelView: View {
    let actions: MenuPanelActions

    @ObservedObject private var settings = AppSettings.shared
    @ObservedObject private var permissions = Permissions.shared
    @ObservedObject private var updater = Updater.shared

    static let width: CGFloat = 280

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            header
            if !permissions.allGranted {
                notice("Permissions needed", symbol: "exclamationmark.triangle",
                       action: "Fix…", perform: actions.openPermissions)
            }
            if updater.status.showsInPanel {
                notice(updater.status.message, symbol: "arrow.down.circle",
                       action: "View…", perform: actions.checkForUpdates)
            }

            PanelDivider()
            overlayControls
            PanelDivider()
            switches
            PanelDivider()

            MenuRow(title: "Settings…", shortcut: "⌘,", perform: actions.openSettings)
            if updater.isAvailable {
                MenuRow(title: updater.status.menuTitle, perform: actions.checkForUpdates)
            }
            PanelDivider()
            MenuRow(title: "Quit Slit", shortcut: "⌘Q", perform: actions.quit)
        }
        .padding(.vertical, 6)
        .padding(.horizontal, 6)
        .frame(width: Self.width)
        .environment(\.dyslexicUI, settings.dyslexicFontEnabled)
    }

    // MARK: - Header

    private var header: some View {
        VStack(alignment: .leading, spacing: 1) {
            HStack(alignment: .firstTextBaseline) {
                Text("Slit")
                    .slitFont(13, .semibold)
                Spacer()
                Text(Updater.currentVersion)
                    .slitFont(11)
                    .foregroundStyle(.tertiary)
            }
            Text("⌘-click a paragraph to start reading")
                .slitFont(11)
                .foregroundStyle(.secondary)
        }
        .padding(.horizontal, 8)
        .padding(.top, 4)
        .padding(.bottom, 2)
        .accessibilityElement(children: .combine)
    }

    private func notice(
        _ text: String, symbol: String, action: String, perform: @escaping () -> Void
    ) -> some View {
        HStack(spacing: 6) {
            Image(systemName: symbol)
                .foregroundStyle(.orange)
            Text(text)
                .slitFont(12)
                .lineLimit(2)
            Spacer(minLength: 4)
            Button(action, action: perform)
                .buttonStyle(.link)
                .slitFont(12)
        }
        .padding(.horizontal, 8)
        .padding(.vertical, 4)
    }

    // MARK: - Overlay

    private var overlayControls: some View {
        VStack(alignment: .leading, spacing: 8) {
            Picker("Mode", selection: $settings.overlayStyle) {
                Text("Dim").tag(OverlayStyle.dim)
                Text("Blur").tag(OverlayStyle.blur)
            }
            .pickerStyle(.segmented)
            .labelsHidden()

            switch settings.overlayStyle {
            case .dim:
                SliderRow(title: "Dim", value: $settings.dimOpacity, range: 0.1...1.0, step: 0.05,
                          display: "\(Int((settings.dimOpacity * 100).rounded()))%")
            case .blur:
                SliderRow(title: "Blur", value: $settings.blurRadius, range: 2...20, step: 1,
                          display: "\(Int(settings.blurRadius)) px")
            }
            if !(settings.manualWordModeEnabled && settings.keepReadTextVisible) {
                SliderRow(
                    title: "Lines",
                    value: Binding(
                        get: { Double(settings.visibleLines) },
                        set: { settings.visibleLines = Int($0) }
                    ),
                    range: 1...5, step: 1,
                    display: "\(settings.visibleLines)"
                )
            }
        }
        .padding(.horizontal, 8)
        .padding(.vertical, 6)
    }

    // MARK: - Switches

    private var switches: some View {
        VStack(spacing: 0) {
            SwitchRow(title: "Word by word", isOn: Binding(
                get: { settings.manualWordModeEnabled },
                set: { settings.setWordByWord($0) }
            ))
            SwitchRow(title: "Auto-advance", isOn: Binding(
                get: { settings.autoAdvanceEnabled },
                set: { settings.setAutoAdvance($0) }
            ))
            SwitchRow(title: "OpenDyslexic", isOn: $settings.dyslexicFontEnabled)
            SwitchRow(title: "Option-drag to select", isOn: $settings.dragSelectEnabled)
            SwitchRow(title: "Highlight tint", isOn: $settings.highlightColorEnabled)
        }
    }
}

/// A thin separator inset like the ones in system menus.
private struct PanelDivider: View {
    var body: some View {
        Divider()
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
    }
}

/// A label, a slider and its value on one line.
private struct SliderRow: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let display: String

    var body: some View {
        HStack(spacing: 8) {
            Text(title)
                .slitFont(12)
                .frame(width: 38, alignment: .leading)
            Slider(value: $value, in: range, step: step)
                .controlSize(.small)
                .labelsHidden()
                .accessibilityLabel(title)
            Text(display)
                .slitFont(11)
                .monospacedDigit()
                .foregroundStyle(.secondary)
                .frame(width: 38, alignment: .trailing)
        }
    }
}

/// A setting name with a small switch on the right.
private struct SwitchRow: View {
    let title: String
    @Binding var isOn: Bool

    var body: some View {
        Toggle(isOn: $isOn) {
            Text(title).slitFont(13)
        }
        .toggleStyle(.switch)
        .controlSize(.mini)
        .padding(.horizontal, 8)
        .padding(.vertical, 4)
    }
}

/// A clickable row that highlights on hover like a menu item.
private struct MenuRow: View {
    let title: String
    var shortcut: String?
    let perform: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: perform) {
            HStack {
                Text(title)
                    .slitFont(13)
                Spacer()
                if let shortcut {
                    Text(shortcut)
                        .slitFont(12)
                        .foregroundStyle(hovering ? Color.white.opacity(0.8) : Color.secondary)
                }
            }
            .foregroundStyle(hovering ? Color.white : Color.primary)
            .padding(.horizontal, 8)
            .padding(.vertical, 4)
            .background(
                RoundedRectangle(cornerRadius: 5)
                    .fill(hovering ? Color.accentColor : Color.clear)
            )
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
    }
}
