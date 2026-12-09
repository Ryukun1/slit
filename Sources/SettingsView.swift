import SwiftUI

/// The Settings window, in the menu-bar panel's look: rounded cards with
/// coloured badges on Slit's warm dark gradient, gold switches, and a gold
/// pill that slides between the tabs.
///
/// The window is as tall as the page it shows: `onHeightChange` reports the
/// height the content needs whenever the tab or the page's rows change.
struct SettingsView: View {
    var onHeightChange: (CGFloat) -> Void = { _ in }

    @ObservedObject var settings = AppSettings.shared
    @ObservedObject private var updater = Updater.shared

    @State private var tab: SettingsTab = .overlay
    /// Which way the page slides: forwards when moving right along the tabs.
    @State private var movingForward = true
    @State private var chromeHeight: CGFloat = 0
    @State private var pageHeights: [SettingsTab: CGFloat] = [:]

    static let width: CGFloat = 640
    private static let pageTop: CGFloat = 16
    private static let pageBottom: CGFloat = 28

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            chrome
                .background(HeightReader(key: ChromeHeightKey.self))

            ZStack(alignment: .topLeading) {
                page
                    .fixedSize(horizontal: false, vertical: true)
                    .background(GeometryReader { proxy in
                        Color.clear.preference(key: PageHeightKey.self, value: [tab: proxy.size.height])
                    })
                    .id(tab)
                    .transition(pageTransition)
            }
            .padding(.horizontal, 28)
            .padding(.top, Self.pageTop)
            .frame(maxWidth: .infinity, alignment: .topLeading)
        }
        .frame(width: Self.width)
        .frame(maxHeight: .infinity, alignment: .top)
        .onPreferenceChange(ChromeHeightKey.self) { chromeHeight = $0 }
        .onPreferenceChange(PageHeightKey.self) { heights in
            pageHeights.merge(heights) { _, new in new }
        }
        .onChange(of: contentHeight) { _, height in reportHeight(height) }
        // "Check for Updates…" from the menu opens Settings on Updates.
        .onAppear(perform: showUpdatesIfAsked)
        .onChange(of: updater.focusRequest) { _, _ in showUpdatesIfAsked() }
        .background(PanelColor.background)
        .environment(\.dyslexicUI, settings.dyslexicFontEnabled)
        .environment(\.rowMetrics, .regular)
        .preferredColorScheme(.dark)
    }

    private var chrome: some View {
        VStack(alignment: .leading, spacing: 0) {
            header
                .padding(.horizontal, 28)
                .padding(.top, 24)
            SettingsTabBar(selection: tabSelection)
                .padding(.horizontal, 28)
                .padding(.top, 18)
        }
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

    // MARK: - Height

    /// What the window needs for the header, the tabs and this tab's page.
    private var contentHeight: CGFloat {
        guard chromeHeight > 0, let pageHeight = pageHeights[tab] else { return 0 }
        return (chromeHeight + Self.pageTop + pageHeight + Self.pageBottom).rounded(.up)
    }

    private func reportHeight(_ height: CGFloat) {
        guard height > 0 else { return }
        onHeightChange(height)
    }

    // MARK: - Tabs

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

// MARK: - Measuring

private struct ChromeHeightKey: PreferenceKey {
    static let defaultValue: CGFloat = 0
    static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) {
        value = max(value, nextValue())
    }
}

/// Each page's height, by tab, so a page sliding out doesn't count.
private struct PageHeightKey: PreferenceKey {
    static let defaultValue: [SettingsTab: CGFloat] = [:]
    static func reduce(value: inout [SettingsTab: CGFloat], nextValue: () -> [SettingsTab: CGFloat]) {
        value.merge(nextValue()) { _, new in new }
    }
}

/// Puts the height of the view it is the background of into `key`.
private struct HeightReader<Key: PreferenceKey>: View where Key.Value == CGFloat {
    let key: Key.Type

    var body: some View {
        GeometryReader { proxy in
            Color.clear.preference(key: key, value: proxy.size.height)
        }
    }
}
