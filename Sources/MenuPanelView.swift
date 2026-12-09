import SwiftUI

/// What the menu-bar panel's buttons do; the app delegate fills these in.
struct MenuPanelActions {
    var openSettings: () -> Void
    var openPermissions: () -> Void
    /// Checks in place: the panel shows the result and stays open.
    var checkForUpdates: () -> Void
    var quit: () -> Void
}

/// The panel that drops down from Slit's menu-bar icon.
///
/// Grouped rounded sections on Slit's warm dark background: a sliding
/// Dim/Blur switch with its sliders, the reading switches each with a
/// coloured badge, updates, Settings and Quit.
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
            if showsUpdateCard {
                UpdateStatusCard(updater: updater, includesCheck: false)
                    .transition(.opacity.combined(with: .move(edge: .top)))
            }
            overlayGroup
            switchesGroup
            actionsGroup
        }
        .padding(12)
        .frame(width: Self.width)
        .background(PanelColor.background)
        .environment(\.dyslexicUI, settings.dyslexicFontEnabled)
        .environment(\.rowMetrics, .compact)
        .preferredColorScheme(.dark)
        .animation(PanelMotion.fade, value: permissions.allGranted)
        .animation(PanelMotion.fade, value: showsUpdateCard)
        .animation(PanelMotion.fade, value: settings.overlayStyle)
    }

    /// An update to answer or on its way in, or a check that failed.
    private var showsUpdateCard: Bool {
        if case .failed = updater.status { return true }
        return updater.status.showsInPanel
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
            VersionPill()
        }
        .padding(.horizontal, 2)
    }

    // MARK: - Groups

    private var overlayGroup: some View {
        PanelGroup {
            VStack(spacing: 12) {
                SlidingPicker(overlayStyle: $settings.overlayStyle)
                OverlayAmountSlider(settings: settings)
                if !(settings.manualWordModeEnabled && settings.keepReadTextVisible) {
                    VisibleLinesSlider(settings: settings)
                }
            }
            .padding(12)
        }
    }

    private var switchesGroup: some View {
        PanelRows {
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
    }

    private var actionsGroup: some View {
        PanelRows {
            ActionRow(title: "Settings…", symbol: "gearshape.fill", color: PanelColor.gray,
                      shortcut: "⌘,", perform: actions.openSettings)
            if updater.isAvailable {
                RowDivider()
                ActionRow(title: "Check for Updates", symbol: "arrow.triangle.2.circlepath",
                          color: PanelColor.green, perform: actions.checkForUpdates) {
                    checkRowDetail
                }
            }
            RowDivider()
            ActionRow(title: "Quit Slit", symbol: "power", color: PanelColor.red,
                      shortcut: "⌘Q", perform: actions.quit)
        }
    }

    /// A spinner while checking, then the answer, right in the row.
    @ViewBuilder
    private var checkRowDetail: some View {
        switch updater.status {
        case .checking:
            ProgressView().controlSize(.mini)
        case .upToDate:
            Label("Up to date", systemImage: "checkmark")
                .labelStyle(.titleAndIcon)
                .slitFont(11, .medium)
                .foregroundStyle(PanelColor.green)
                .transition(.opacity)
        default:
            EmptyView()
        }
    }
}

/// The running version, in a small pill.
struct VersionPill: View {
    var body: some View {
        Text(Updater.currentVersion)
            .slitFont(10, .semibold)
            .monospacedDigit()
            .foregroundStyle(SlitPalette.inkSoft)
            .padding(.horizontal, 7)
            .padding(.vertical, 3)
            .background(Capsule().fill(PanelColor.track))
    }
}

/// How strong the dim or blur is, depending on which one is chosen.
struct OverlayAmountSlider: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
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
    }
}

/// How many lines the reading slit shows.
struct VisibleLinesSlider: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        PanelSlider(
            title: "Lines", symbol: "text.alignleft",
            value: Binding(
                get: { Double(settings.visibleLines) },
                set: { settings.visibleLines = Int($0) }
            ),
            range: 1...5, step: 1,
            display: settings.visibleLines == 1 ? "1 line" : "\(settings.visibleLines) lines"
        )
    }
}
