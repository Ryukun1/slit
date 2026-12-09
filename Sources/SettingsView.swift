import SwiftUI

/// The Settings window, in the menu-bar panel's look: rounded cards with
/// coloured badges on Slit's warm dark gradient, gold switches, and a gold
/// pill that slides between the tabs.
struct SettingsView: View {
    @ObservedObject var settings = AppSettings.shared
    @ObservedObject private var updater = Updater.shared

    @State private var tab: SettingsTab = .overlay
    /// Which way the page slides: forwards when moving right along the tabs.
    @State private var movingForward = true

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            header
                .padding(.horizontal, 28)
                .padding(.top, 24)

            SettingsTabBar(selection: tabSelection)
                .padding(.horizontal, 28)
                .padding(.top, 18)
                .padding(.bottom, 6)

            ScrollView(.vertical, showsIndicators: false) {
                page
                    .padding(.horizontal, 28)
                    .padding(.top, 16)
                    .padding(.bottom, 36)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .id(tab)
                    .transition(pageTransition)
            }
            .scrollContentBackground(.hidden)
            .clipped()
        }
        // "Check for Updates…" from the menu opens Settings on Updates.
        .onAppear(perform: showUpdatesIfAsked)
        .onChange(of: updater.focusRequest) { _, _ in showUpdatesIfAsked() }
        .frame(width: 640, height: 680)
        .background(PanelColor.background)
        .environment(\.dyslexicUI, settings.dyslexicFontEnabled)
        .environment(\.rowMetrics, .regular)
        .preferredColorScheme(.dark)
    }

    @ViewBuilder
    private var page: some View {
        switch tab {
        case .overlay: OverlaySettingsPage(settings: settings)
        case .reading: ReadingSettingsPage(settings: settings)
        case .selection: SelectionSettingsPage(settings: settings)
        case .font: FontSettingsPage(settings: settings)
        case .shortcuts: ShortcutsSettingsPage(settings: settings)
        case .updates: UpdatesSettingsPage(updater: updater)
        case .about: AboutSettingsPage()
        }
    }

    /// Changing tab slides the new page in from the side it lies on.
    private var tabSelection: Binding<SettingsTab> {
        Binding(
            get: { tab },
            set: { newTab in
                movingForward = Self.index(of: newTab) >= Self.index(of: tab)
                withAnimation(PanelMotion.slide) { tab = newTab }
            }
        )
    }

    private var pageTransition: AnyTransition {
        let offset: CGFloat = movingForward ? 24 : -24
        return .asymmetric(
            insertion: .opacity.combined(with: .offset(x: offset)),
            removal: .opacity.combined(with: .offset(x: -offset))
        )
    }

    private static func index(of tab: SettingsTab) -> Int {
        SettingsTab.allCases.firstIndex(of: tab) ?? 0
    }

    private func showUpdatesIfAsked() {
        guard updater.takeFocusRequest() else { return }
        tabSelection.wrappedValue = .updates
    }

    // MARK: - Header

    private var header: some View {
        HStack(spacing: 12) {
            LogoView(size: 40)
                .shadow(color: .black.opacity(0.35), radius: 8, y: 3)
            VStack(alignment: .leading, spacing: 2) {
                Text("Slit")
                    .slitFont(20, .bold)
                    .foregroundStyle(SlitPalette.ink)
                Text("⌘-click a paragraph to read it")
                    .slitFont(12)
                    .foregroundStyle(SlitPalette.inkSoft)
            }
            Spacer()
            VersionPill()
        }
    }
}
