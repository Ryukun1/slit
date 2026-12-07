import SwiftUI

/// What the menu-bar panel's buttons do; the app delegate fills these in.
struct MenuPanelActions {
    var openSettings: () -> Void
    var openPermissions: () -> Void
    var checkForUpdates: () -> Void
    var quit: () -> Void
}

/// The panel that drops down from Slit's menu-bar icon: quick switches for
/// the settings people change while reading, the two sliders they reach for
/// most, and the way to Settings, updates and Quit.
struct MenuPanelView: View {
    let actions: MenuPanelActions

    @ObservedObject private var settings = AppSettings.shared
    @ObservedObject private var permissions = Permissions.shared
    @ObservedObject private var updater = Updater.shared

    static let width: CGFloat = 340

    var body: some View {
        VStack(spacing: 12) {
            header
            if !permissions.allGranted { permissionsNotice }
            if updater.status.showsInPanel { updateNotice }
            quickSwitches
            slidersCard
            footer
        }
        .padding(16)
        .frame(width: Self.width)
        .background(SlitPalette.bg)
        .preferredColorScheme(.dark)
        .animation(.easeInOut(duration: 0.2), value: settings.overlayStyle)
        .animation(.easeInOut(duration: 0.2), value: permissions.allGranted)
    }

    // MARK: - Header

    private var header: some View {
        HStack(spacing: 12) {
            LogoView(size: 36)
            VStack(alignment: .leading, spacing: 2) {
                Text("Slit")
                    .font(.system(size: 16, weight: .bold))
                    .foregroundStyle(SlitPalette.ink)
                Text(permissions.allGranted ? "⌘ + click a paragraph to start reading" : "Needs permissions to work")
                    .font(.system(size: 11, weight: .medium))
                    .foregroundStyle(SlitPalette.inkSoft)
            }
            Spacer(minLength: 0)
            Text("v\(Updater.currentVersion)")
                .font(.system(size: 10, weight: .bold))
                .monospacedDigit()
                .foregroundStyle(SlitPalette.inkSoft)
        }
        .padding(.horizontal, 4)
        .padding(.bottom, 2)
    }

    // MARK: - Notices

    private var permissionsNotice: some View {
        notice(
            symbol: "exclamationmark.triangle.fill", tint: Color(nsColor: .systemOrange),
            text: "Screen Recording and Accessibility are needed.",
            button: "Fix", action: actions.openPermissions
        )
    }

    private var updateNotice: some View {
        notice(
            symbol: "arrow.down.circle.fill", tint: SlitPalette.accent,
            text: updater.status.message,
            button: "View", action: actions.checkForUpdates
        )
    }

    private func notice(
        symbol: String, tint: Color, text: String, button: String, action: @escaping () -> Void
    ) -> some View {
        HStack(spacing: 10) {
            Image(systemName: symbol)
                .foregroundStyle(tint)
            Text(text)
                .font(.system(size: 12, weight: .medium))
                .foregroundStyle(SlitPalette.ink)
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 4)
            Button(button, action: action)
                .buttonStyle(.plain)
                .font(.system(size: 11, weight: .bold))
                .foregroundStyle(SlitPalette.bg)
                .padding(.horizontal, 10)
                .frame(height: 22)
                .background(Capsule().fill(tint))
        }
        .padding(12)
        .background(card)
        .transition(.opacity.combined(with: .move(edge: .top)))
    }

    // MARK: - Quick switches

    private var quickSwitches: some View {
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 3), spacing: 8) {
            QuickTile(
                title: settings.overlayStyle == .dim ? "Dim" : "Blur",
                symbol: settings.overlayStyle.icon, isOn: true
            ) {
                settings.overlayStyle = settings.overlayStyle == .dim ? .blur : .dim
            }
            QuickTile(title: "Word by word", symbol: "text.word.spacing",
                      isOn: settings.manualWordModeEnabled) {
                settings.setWordByWord(!settings.manualWordModeEnabled)
            }
            QuickTile(title: "Auto-advance", symbol: "timer",
                      isOn: settings.autoAdvanceEnabled) {
                settings.setAutoAdvance(!settings.autoAdvanceEnabled)
            }
            QuickTile(title: "OpenDyslexic", symbol: "textformat",
                      isOn: settings.dyslexicFontEnabled) {
                settings.dyslexicFontEnabled.toggle()
            }
            QuickTile(title: "Drag select", symbol: "rectangle.dashed",
                      isOn: settings.dragSelectEnabled) {
                settings.dragSelectEnabled.toggle()
            }
            QuickTile(title: "Tint", symbol: "paintpalette",
                      isOn: settings.highlightColorEnabled) {
                settings.highlightColorEnabled.toggle()
            }
        }
    }

    // MARK: - Sliders

    private var slidersCard: some View {
        VStack(spacing: 14) {
            switch settings.overlayStyle {
            case .dim:
                PanelSlider(title: "Dim", value: $settings.dimOpacity, range: 0.1...1.0, step: 0.05,
                            display: "\(Int(settings.dimOpacity * 100))%")
            case .blur:
                PanelSlider(title: "Blur", value: $settings.blurRadius, range: 2...20, step: 1,
                            display: "\(Int(settings.blurRadius)) px")
            }
            if !(settings.manualWordModeEnabled && settings.keepReadTextVisible) {
                PanelSlider(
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
        .padding(14)
        .background(card)
    }

    // MARK: - Footer

    private var footer: some View {
        HStack(spacing: 8) {
            FooterButton(title: "Settings", symbol: "gearshape", action: actions.openSettings)
            if updater.isAvailable {
                FooterButton(title: "Updates", symbol: "arrow.triangle.2.circlepath",
                             action: actions.checkForUpdates)
            }
            FooterButton(title: "Quit", symbol: "power", action: actions.quit)
        }
    }

    private var card: some View {
        RoundedRectangle(cornerRadius: 12)
            .fill(SlitPalette.card)
            .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(SlitPalette.rule, lineWidth: 1))
    }
}

/// A square switch with an icon and a name, gold when on.
private struct QuickTile: View {
    let title: String
    let symbol: String
    let isOn: Bool
    let action: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            VStack(spacing: 6) {
                Image(systemName: symbol)
                    .font(.system(size: 16, weight: .medium))
                    .frame(height: 20)
                Text(title)
                    .font(.system(size: 10, weight: .semibold))
                    .lineLimit(1)
                    .minimumScaleFactor(0.8)
            }
            .foregroundStyle(isOn ? SlitPalette.accent : SlitPalette.inkSoft)
            .frame(maxWidth: .infinity)
            .padding(.vertical, 12)
            .background(
                RoundedRectangle(cornerRadius: 12)
                    .fill(isOn ? SlitPalette.accent.opacity(0.14) : (hovering ? SlitPalette.bgSoft : SlitPalette.card))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 12)
                    .strokeBorder(isOn ? SlitPalette.accent.opacity(0.35) : SlitPalette.rule, lineWidth: 1)
            )
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .animation(.easeInOut(duration: 0.15), value: isOn)
        .accessibilityLabel(title)
        .accessibilityValue(isOn ? "On" : "Off")
    }
}

/// A labelled slider sized for the panel.
private struct PanelSlider: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let display: String

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text(title)
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(SlitPalette.ink)
                Spacer()
                Text(display)
                    .font(.system(size: 11, weight: .bold))
                    .monospacedDigit()
                    .foregroundStyle(SlitPalette.inkSoft)
            }
            Slider(value: $value, in: range, step: step)
                .tint(SlitPalette.accent)
                .controlSize(.small)
                .accessibilityLabel(title)
        }
    }
}

/// One of the wide buttons along the bottom of the panel.
private struct FooterButton: View {
    let title: String
    let symbol: String
    let action: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            HStack(spacing: 6) {
                Image(systemName: symbol)
                Text(title)
            }
            .font(.system(size: 12, weight: .semibold))
            .foregroundStyle(SlitPalette.ink)
            .frame(maxWidth: .infinity)
            .frame(height: 34)
            .background(
                RoundedRectangle(cornerRadius: 10)
                    .fill(hovering ? SlitPalette.bgSoft : SlitPalette.card)
            )
            .overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(SlitPalette.rule, lineWidth: 1))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
    }
}
