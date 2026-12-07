import Testing
@testable import TextReaderHelper

@Suite("Settings tabs")
struct SettingsTabTests {
    @Test("Every tab has a name and an icon")
    func labelled() {
        for tab in SettingsTab.allCases {
            #expect(!tab.title.isEmpty)
            #expect(!tab.symbol.isEmpty)
        }
    }

    @Test("Settings opens on Overlay, the most used tab")
    func defaultTab() {
        #expect(SettingsTab.allCases.first == .overlay)
    }

    @Test("Each setting group has exactly one tab")
    func uniqueTitles() {
        let titles = SettingsTab.allCases.map(\.title)
        #expect(Set(titles).count == titles.count)
    }
}
