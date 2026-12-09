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
/// Grouped rounded sections on Slit's warm dark background: a sliding
/// Dim/Blur switch with its sliders, the reading switches each with a
/// coloured badge, and Settings, updates and Quit.
struct MenuPanelView: View {
    let actions: MenuPanelActions

    @ObservedObject private var settings = AppSettings.shared
    @ObservedObject private var permissions = Permissions.shared
    @ObservedObject private var updater = Updater.shared

    static let width: CGFloat = 300

    var body: some View {
        VStack(spacing: 10) {
            header
            if !permissions.allGranted {
                PanelNotice(text: "Screen Recording and Accessibility are needed.",
                            symbol: "exclamationmark.triangle.fill", tint: PanelColor.orange,
                            button: "Fix", perform: actions.openPermissions)
            }
            if updater.status.showsInPanel {
                PanelNotice(text: updater.status.message,
                            symbol: "arrow.down.circle.fill", tint: PanelColor.green,
                            button: "View", perform: actions.checkForUpdates)
            }
            overlayGroup
            switchesGroup
            actionsGroup
        }
        .padding(12)
        .frame(width: Self.width)
        .background(PanelColor.background)
        .environment(\.dyslexicUI, settings.dyslexicFontEnabled)
        .preferredColorScheme(.dark)
        .animation(.easeInOut(duration: 0.2), value: permissions.allGranted)
    }

    // MARK: - Header

    private var header: some View {
        HStack(spacing: 10) {
            LogoView(size: 30)
            VStack(alignment: .leading, spacing: 1) {
                Text("Slit")
                    .slitFont(14, .semibold)
                    .foregroundStyle(SlitPalette.ink)
                Text("⌘-click a paragraph to read it")
                    .slitFont(11)
                    .foregroundStyle(SlitPalette.inkSoft)
            }
            Spacer(minLength: 4)
            Text(Updater.currentVersion)
                .slitFont(10, .semibold)
                .monospacedDigit()
                .foregroundStyle(SlitPalette.inkSoft)
                .padding(.horizontal, 7)
                .padding(.vertical, 3)
                .background(Capsule().fill(Color.white.opacity(0.07)))
        }
        .padding(.horizontal, 2)
    }

    // MARK: - Groups

    private var overlayGroup: some View {
        PanelGroup {
            VStack(spacing: 12) {
                ModeSwitch(selection: $settings.overlayStyle)
                switch settings.overlayStyle {
                case .dim:
                    PanelSlider(title: "Dim", symbol: "sun.min.fill",
                                value: $settings.dimOpacity, range: 0.1...1.0, step: 0.05,
                                display: "\(Int((settings.dimOpacity * 100).rounded()))%")
                case .blur:
                    PanelSlider(title: "Blur", symbol: "drop.fill",
                                value: $settings.blurRadius, range: 2...20, step: 1,
                                display: "\(Int(settings.blurRadius)) px")
                }
                if !(settings.manualWordModeEnabled && settings.keepReadTextVisible) {
                    PanelSlider(
                        title: "Lines", symbol: "text.alignleft",
                        value: Binding(
                            get: { Double(settings.visibleLines) },
                            set: { settings.visibleLines = Int($0) }
                        ),
                        range: 1...5, step: 1,
                        display: "\(settings.visibleLines)"
                    )
                }
            }
            .padding(12)
        }
    }

    private var switchesGroup: some View {
        PanelGroup {
            VStack(spacing: 0) {
                SwitchRow(title: "Word by word", symbol: "text.word.spacing", color: PanelColor.indigo,
                          isOn: Binding(get: { settings.manualWordModeEnabled },
                                        set: { settings.setWordByWord($0) }))
                RowDivider()
                SwitchRow(title: "Auto-advance", symbol: "timer", color: PanelColor.orange,
                          isOn: Binding(get: { settings.autoAdvanceEnabled },
                                        set: { settings.setAutoAdvance($0) }))
                RowDivider()
                SwitchRow(title: "OpenDyslexic", symbol: "textformat", color: PanelColor.teal,
                          isOn: $settings.dyslexicFontEnabled)
                RowDivider()
                SwitchRow(title: "Option-drag to select", symbol: "rectangle.dashed", color: PanelColor.blue,
                          isOn: $settings.dragSelectEnabled)
                RowDivider()
                SwitchRow(title: "Highlight tint", symbol: "paintpalette.fill", color: PanelColor.pink,
                          isOn: $settings.highlightColorEnabled)
            }
            .padding(.vertical, 4)
        }
    }

    private var actionsGroup: some View {
        PanelGroup {
            VStack(spacing: 0) {
                ActionRow(title: "Settings…", symbol: "gearshape.fill", color: PanelColor.gray,
                          shortcut: "⌘,", perform: actions.openSettings)
                if updater.isAvailable {
                    RowDivider()
                    ActionRow(title: updater.status.menuTitle, symbol: "arrow.triangle.2.circlepath",
                              color: PanelColor.green, perform: actions.checkForUpdates)
                }
                RowDivider()
                ActionRow(title: "Quit Slit", symbol: "power", color: PanelColor.red,
                          shortcut: "⌘Q", perform: actions.quit)
            }
            .padding(.vertical, 4)
        }
    }
}

// MARK: - Colours

/// The panel's colours: Slit's warm dark base, with a distinct colour for
/// each row's badge so rows are easy to tell apart at a glance.
private enum PanelColor {
    static let background = LinearGradient(
        colors: [Color(red: 0.13, green: 0.125, blue: 0.12), SlitPalette.bg],
        startPoint: .top, endPoint: .bottom
    )
    static let group = Color.white.opacity(0.05)
    static let groupBorder = Color.white.opacity(0.07)
    static let track = Color.white.opacity(0.07)

    static let indigo = Color(red: 0.42, green: 0.40, blue: 0.95)
    static let orange = Color(red: 0.96, green: 0.58, blue: 0.22)
    static let teal = Color(red: 0.18, green: 0.70, blue: 0.68)
    static let blue = Color(red: 0.27, green: 0.55, blue: 0.98)
    static let pink = Color(red: 0.93, green: 0.36, blue: 0.58)
    static let green = Color(red: 0.30, green: 0.75, blue: 0.45)
    static let red = Color(red: 0.92, green: 0.33, blue: 0.30)
    static let gray = Color(red: 0.50, green: 0.50, blue: 0.54)
}

// MARK: - Building blocks

/// A rounded section that rows sit in.
private struct PanelGroup<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        content
            .frame(maxWidth: .infinity)
            .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(PanelColor.group))
            .overlay(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .strokeBorder(PanelColor.groupBorder, lineWidth: 1)
            )
    }
}

/// A small coloured rounded square holding a white symbol.
private struct IconBadge: View {
    let symbol: String
    let color: Color

    var body: some View {
        Image(systemName: symbol)
            .font(.system(size: 11, weight: .semibold))
            .foregroundStyle(.white)
            .frame(width: 22, height: 22)
            .background(
                RoundedRectangle(cornerRadius: 6, style: .continuous)
                    .fill(color.gradient)
            )
    }
}

private struct RowDivider: View {
    var body: some View {
        Rectangle()
            .fill(PanelColor.groupBorder)
            .frame(height: 1)
            .padding(.leading, 44)
    }
}

/// Dim or Blur, as a full-width track with a sliding gold thumb.
private struct ModeSwitch: View {
    @Binding var selection: OverlayStyle

    @Namespace private var thumb

    var body: some View {
        HStack(spacing: 0) {
            ForEach(OverlayStyle.allCases) { style in
                let isOn = style == selection
                Button {
                    withAnimation(.spring(response: 0.28, dampingFraction: 0.82)) {
                        selection = style
                    }
                } label: {
                    HStack(spacing: 6) {
                        Image(systemName: style.icon)
                            .font(.system(size: 11, weight: .semibold))
                        Text(style.label)
                            .slitFont(12, .semibold)
                    }
                    .foregroundStyle(isOn ? SlitPalette.bg : SlitPalette.inkSoft)
                    .frame(maxWidth: .infinity)
                    .frame(height: 28)
                    .background {
                        if isOn {
                            Capsule()
                                .fill(SlitPalette.accent)
                                .matchedGeometryEffect(id: "thumb", in: thumb)
                        }
                    }
                    .contentShape(Capsule())
                }
                .buttonStyle(.plain)
            }
        }
        .padding(3)
        .background(Capsule().fill(PanelColor.track))
    }
}

/// A slider with its name and value above it. Moves smoothly and snaps to
/// `step`, without tick marks.
private struct PanelSlider: View {
    let title: String
    let symbol: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let display: String

    var body: some View {
        VStack(spacing: 6) {
            HStack(spacing: 6) {
                Image(systemName: symbol)
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(SlitPalette.accent)
                    .frame(width: 14)
                Text(title)
                    .slitFont(12, .medium)
                    .foregroundStyle(SlitPalette.ink)
                Spacer()
                Text(display)
                    .slitFont(11, .semibold)
                    .monospacedDigit()
                    .foregroundStyle(SlitPalette.ink)
                    .padding(.horizontal, 7)
                    .padding(.vertical, 2)
                    .background(Capsule().fill(PanelColor.track))
            }
            Slider(
                value: Binding(
                    get: { value },
                    set: { value = (($0 / step).rounded() * step).clamped(to: range) }
                ),
                in: range
            )
            .tint(SlitPalette.accent)
            .controlSize(.small)
            .labelsHidden()
            .accessibilityLabel(title)
        }
    }
}

/// A badge, a name and a switch, all on one line.
private struct SwitchRow: View {
    let title: String
    let symbol: String
    let color: Color
    @Binding var isOn: Bool

    var body: some View {
        HStack(spacing: 10) {
            IconBadge(symbol: symbol, color: color)
            Text(title)
                .slitFont(13)
                .foregroundStyle(SlitPalette.ink)
                .lineLimit(1)
            Spacer(minLength: 8)
            Toggle(title, isOn: $isOn)
                .labelsHidden()
                .toggleStyle(.switch)
                .controlSize(.mini)
                .tint(SlitPalette.accent)
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 6)
    }
}

/// A badge and a name that act like a menu item, lighting up on hover.
private struct ActionRow: View {
    let title: String
    let symbol: String
    let color: Color
    var shortcut: String?
    let perform: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: perform) {
            HStack(spacing: 10) {
                IconBadge(symbol: symbol, color: color)
                Text(title)
                    .slitFont(13)
                    .foregroundStyle(SlitPalette.ink)
                Spacer(minLength: 8)
                if let shortcut {
                    Text(shortcut)
                        .slitFont(11)
                        .foregroundStyle(SlitPalette.inkSoft)
                }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 6)
            .background(
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .fill(hovering ? Color.white.opacity(0.07) : .clear)
                    .padding(.horizontal, 4)
            )
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
    }
}

/// A short warning or update line with one button.
private struct PanelNotice: View {
    let text: String
    let symbol: String
    let tint: Color
    let button: String
    let perform: () -> Void

    var body: some View {
        HStack(spacing: 10) {
            Image(systemName: symbol)
                .font(.system(size: 14))
                .foregroundStyle(tint)
            Text(text)
                .slitFont(12, .medium)
                .foregroundStyle(SlitPalette.ink)
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 6)
            Button(button, action: perform)
                .buttonStyle(.plain)
                .slitFont(11, .semibold)
                .foregroundStyle(SlitPalette.bg)
                .padding(.horizontal, 10)
                .frame(height: 22)
                .background(Capsule().fill(tint))
        }
        .padding(10)
        .background(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .fill(tint.opacity(0.12))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .strokeBorder(tint.opacity(0.25), lineWidth: 1)
        )
        .transition(.opacity.combined(with: .move(edge: .top)))
    }
}
