import CoreGraphics
import Testing
@testable import TextReaderHelper

@Suite("Settings window fits its page")
struct SettingsWindowFitTests {
    let screen = CGRect(x: 0, y: 0, width: 1440, height: 875)

    @Test("Growing or shrinking keeps the top edge where it was")
    func keepsTop() {
        let current = CGRect(x: 100, y: 200, width: 640, height: 500)
        let taller = SettingsWindowFit.frame(current: current, contentHeight: 600, width: 640, screen: screen)
        #expect(taller.maxY == current.maxY)
        #expect(taller.height == 600)
        let shorter = SettingsWindowFit.frame(current: current, contentHeight: 380, width: 640, screen: screen)
        #expect(shorter.maxY == current.maxY)
        #expect(shorter.height == 380)
        #expect(shorter.minX == 100)
        #expect(shorter.width == 640)
    }

    @Test("Never taller than the screen")
    func capsHeight() {
        let current = CGRect(x: 0, y: 100, width: 640, height: 500)
        let frame = SettingsWindowFit.frame(current: current, contentHeight: 2000, width: 640, screen: screen)
        #expect(frame.height == screen.height)
        #expect(frame.minY >= screen.minY)
    }

    @Test("Growing past the bottom of the screen moves the window up")
    func staysOnScreen() {
        let current = CGRect(x: 0, y: 20, width: 640, height: 300)
        let frame = SettingsWindowFit.frame(current: current, contentHeight: 500, width: 640, screen: screen)
        #expect(frame.minY == screen.minY)
        #expect(frame.height == 500)
    }
}
