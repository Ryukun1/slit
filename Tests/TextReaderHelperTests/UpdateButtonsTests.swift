import Testing
@testable import TextReaderHelper

@Suite("Which update buttons show")
struct UpdateButtonsTests {
    @Test("A found update asks: skip, later or install")
    func availableAsks() {
        let buttons = UpdateStatus.available(version: "2.0")
            .buttons(awaitingChoice: true, canCancel: false)
        #expect(buttons == [.skip, .later, .install])
        #expect(UpdateButton.install.title(for: .available(version: "2.0")) == "Install Update")
    }

    @Test("A downloaded update offers a restart")
    func readyAsks() {
        let status = UpdateStatus.readyToInstall(version: "2.0")
        #expect(status.buttons(awaitingChoice: true, canCancel: false) == [.skip, .later, .install])
        #expect(UpdateButton.install.title(for: status) == "Restart to Update")
    }

    @Test("A found update nobody can answer yet offers a new check")
    func availableNoChoice() {
        #expect(UpdateStatus.available(version: "2.0")
            .buttons(awaitingChoice: false, canCancel: false) == [.check])
    }

    @Test("Checking or downloading can be cancelled when Sparkle allows it", arguments: [
        UpdateStatus.checking, .downloading(fraction: 0.4),
    ])
    func cancellable(status: UpdateStatus) {
        #expect(status.buttons(awaitingChoice: false, canCancel: true) == [.cancel])
        #expect(status.buttons(awaitingChoice: false, canCancel: false).isEmpty)
    }

    @Test("Preparing and installing have no buttons, only a spinner", arguments: [
        UpdateStatus.preparing(fraction: 0.5), .installing,
    ])
    func busy(status: UpdateStatus) {
        #expect(status.buttons(awaitingChoice: false, canCancel: false).isEmpty)
        #expect(status.showsSpinner)
    }

    @Test("At rest, the only button is a new check", arguments: [
        UpdateStatus.idle, .upToDate, .failed(message: "x"),
    ])
    func atRest(status: UpdateStatus) {
        #expect(status.buttons(awaitingChoice: false, canCancel: false) == [.check])
        #expect(!status.showsSpinner)
    }

    @Test("A check spins")
    func checkingSpins() {
        #expect(UpdateStatus.checking.showsSpinner)
    }
}
