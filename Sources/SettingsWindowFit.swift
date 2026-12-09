import CoreGraphics

/// Where the Settings window goes when its page needs a different height:
/// the top edge stays put, and the window stays on screen.
enum SettingsWindowFit {
    static func frame(current: CGRect, contentHeight: CGFloat, width: CGFloat, screen: CGRect) -> CGRect {
        let height = min(contentHeight, screen.height)
        var originY = current.maxY - height
        if originY < screen.minY { originY = screen.minY }
        return CGRect(x: current.minX, y: originY, width: width, height: height)
    }
}
