import SwiftUI
import Testing
@testable import TextReaderHelper

@Suite("OpenDyslexic for Slit's own text")
struct DyslexicFontTests {
    @Test("Heavier weights use the bold face", arguments: [Font.Weight.semibold, .bold, .heavy, .black])
    func boldFace(weight: Font.Weight) {
        #expect(DyslexicFont.name(for: weight) == DyslexicFont.bold)
    }

    @Test("Lighter weights use the regular face", arguments: [Font.Weight.regular, .medium, .light])
    func regularFace(weight: Font.Weight) {
        #expect(DyslexicFont.name(for: weight) == DyslexicFont.regular)
    }

    @Test("Text is a little smaller, since OpenDyslexic runs wide")
    func smaller() {
        #expect(DyslexicFont.uiSize(14) < 14)
        #expect(DyslexicFont.uiSize(14) > 10)
    }

    @Test("Both faces register and can be used", arguments: [DyslexicFont.regular, DyslexicFont.bold])
    func registers(name: String) {
        DyslexicFont.registerOnce()
        #expect(NSFont(name: name, size: 12) != nil)
    }
}
