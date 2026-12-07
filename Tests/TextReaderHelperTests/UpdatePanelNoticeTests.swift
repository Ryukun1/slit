import Testing
@testable import TextReaderHelper

@Suite("Update notice in the menu-bar panel")
struct UpdatePanelNoticeTests {
    @Test("A waiting or running update is shown", arguments: [
        UpdateStatus.available(version: "2.0"), .readyToInstall(version: "2.0"),
        .downloading(fraction: 0.5), .preparing(fraction: 0.2), .installing,
    ])
    func shown(status: UpdateStatus) {
        #expect(status.showsInPanel)
    }

    @Test("Nothing to act on is not shown", arguments: [
        UpdateStatus.idle, .checking, .upToDate, .failed(message: "x"),
    ])
    func hidden(status: UpdateStatus) {
        #expect(!status.showsInPanel)
    }
}
