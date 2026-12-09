import AppKit
import SwiftUI

/// Shows `MenuPanelView` in a popover under Slit's menu-bar icon.
@MainActor
final class MenuPanelController: NSObject, NSPopoverDelegate {
    private let popover = NSPopover()
    private weak var button: NSStatusBarButton?
    /// Watches clicks in other apps while the panel is open.
    private var outsideClickMonitor: Any?
    private var resignObserver: NSObjectProtocol?

    init(button: NSStatusBarButton, actions: MenuPanelActions) {
        self.button = button
        super.init()

        // Actions that open a window close the panel first, so the window is
        // not left behind it. Update checks stay in the panel.
        let closing = MenuPanelActions(
            openSettings: { [weak self] in self?.close(); actions.openSettings() },
            openPermissions: { [weak self] in self?.close(); actions.openPermissions() },
            checkForUpdates: actions.checkForUpdates,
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
        Updater.shared.panelIsShowing = true
        watchForOutsideClicks()
    }

    private func close() {
        guard popover.isShown else { return }
        popover.performClose(nil)
    }

    /// A transient popover only closes on clicks inside Slit. Clicking
    /// another app's window, or switching apps, closes it too.
    private func watchForOutsideClicks() {
        stopWatchingForOutsideClicks()
        outsideClickMonitor = NSEvent.addGlobalMonitorForEvents(
            matching: [.leftMouseDown, .rightMouseDown, .otherMouseDown]
        ) { [weak self] _ in
            Task { @MainActor in self?.close() }
        }
        resignObserver = NotificationCenter.default.addObserver(
            forName: NSApplication.didResignActiveNotification, object: nil, queue: .main
        ) { [weak self] _ in
            Task { @MainActor in self?.close() }
        }
    }

    private func stopWatchingForOutsideClicks() {
        if let outsideClickMonitor { NSEvent.removeMonitor(outsideClickMonitor) }
        outsideClickMonitor = nil
        if let resignObserver { NotificationCenter.default.removeObserver(resignObserver) }
        resignObserver = nil
    }

    func popoverDidClose(_ notification: Notification) {
        button?.highlight(false)
        Updater.shared.panelIsShowing = false
        stopWatchingForOutsideClicks()
    }
}
