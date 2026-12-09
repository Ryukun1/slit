import AppKit
import SwiftUI

/// Shows `MenuPanelView` in a popover under Slit's menu-bar icon.
@MainActor
final class MenuPanelController: NSObject, NSPopoverDelegate {
    private let popover = NSPopover()
    private weak var button: NSStatusBarButton?

    init(button: NSStatusBarButton, actions: MenuPanelActions) {
        self.button = button
        super.init()

        // Every action closes the panel first, so a window it opens is not
        // left behind it.
        let closing = MenuPanelActions(
            openSettings: { [weak self] in self?.close(); actions.openSettings() },
            openPermissions: { [weak self] in self?.close(); actions.openPermissions() },
            checkForUpdates: { [weak self] in self?.close(); actions.checkForUpdates() },
            quit: actions.quit
        )
        let host = NSHostingController(rootView: MenuPanelView(actions: closing))
        host.sizingOptions = .preferredContentSize
        popover.contentViewController = host
        popover.behavior = .transient
        popover.animates = true
        // The panel draws its own dark background; keep the arrow dark too.
        popover.appearance = NSAppearance(named: .darkAqua)
        popover.delegate = self

        button.target = self
        button.action = #selector(toggle(_:))
    }

    @objc private func toggle(_ sender: Any?) {
        if popover.isShown {
            close()
        } else {
            show()
        }
    }

    private func show() {
        guard let button else { return }
        // A transient popover only closes on outside clicks while its app is
        // active.
        NSApp.activate(ignoringOtherApps: true)
        popover.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
        button.highlight(true)
    }

    private func close() {
        popover.performClose(nil)
    }

    func popoverDidClose(_ notification: Notification) {
        button?.highlight(false)
    }
}
