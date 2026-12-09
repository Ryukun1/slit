import SwiftUI

// One view per Settings tab, built from the panel's cards and rows.

/// A heading and the card under it.
struct SettingsSection<Content: View>: View {
    let title: String
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            SectionTitle(text: title)
            content
        }
    }
}

/// A page's sections, spaced evenly and animated as rows come and go.
struct SettingsPage<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 18) { content }
    }
}

/// A slider in its own padded card.
private struct SliderCard<Slider: View>: View {
    @ViewBuilder let slider: Slider

    var body: some View {
        PanelGroup { slider.padding(12) }
    }
}

// MARK: - Overlay

struct OverlaySettingsPage: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        SettingsPage {
            SettingsSection(title: "Around the slit") {
                PanelGroup {
                    VStack(spacing: 12) {
                        SlidingPicker(overlayStyle: $settings.overlayStyle)
                        OverlayAmountSlider(settings: settings)
                    }
                    .padding(12)
                }
            }
            SettingsSection(title: "The slit") {
                PanelRows {
                    SwitchRow(title: "Slit outline", symbol: "rectangle.inset.filled",
                              color: PanelColor.blue, isOn: $settings.slitOutlineEnabled)
                    RowDivider()
                    SwitchRow(title: "Highlight tint", symbol: "paintpalette.fill",
                              color: PanelColor.pink, isOn: $settings.highlightColorEnabled)
                    if settings.highlightColorEnabled {
                        ColorSwatches(presets: SwatchPresets.highlight,
                                      current: settings.highlightColor,
                                      pick: settings.setHighlightColor)
                            .transition(.opacity)
                    }
                }
            }
        }
        .animation(PanelMotion.fade, value: settings.overlayStyle)
        .animation(PanelMotion.fade, value: settings.highlightColorEnabled)
    }
}

// MARK: - Reading

struct ReadingSettingsPage: View {
    @ObservedObject var settings: AppSettings

    private static let wordModeConflict = "Not with word-by-word reveal"

    var body: some View {
        SettingsPage {
            SettingsSection(title: "Lines") {
                // With word-by-word keeping all read text there is no window
                // to size, so say so instead of showing a slider that does
                // nothing.
                if keepsAllReadText {
                    PanelRows {
                        UnavailableRow(title: "Visible lines", symbol: "text.alignleft",
                                       reason: "Not used while read text stays visible")
                    }
                } else {
                    SliderCard { VisibleLinesSlider(settings: settings) }
                }
            }
            SettingsSection(title: "Word by word") {
                PanelRows {
                    SwitchRow(title: "Word-by-word reveal", symbol: "text.word.spacing",
                              color: PanelColor.indigo,
                              caption: settings.manualWordModeEnabled ? wordModeCaption : nil,
                              isOn: Binding(get: { settings.manualWordModeEnabled },
                                            set: { settings.setWordByWord($0) }))
                    if settings.manualWordModeEnabled {
                        RowDivider()
                        SwitchRow(title: "Keep read text visible", symbol: "eye.fill",
                                  color: PanelColor.indigo, isOn: $settings.keepReadTextVisible)
                    }
                }
            }
            SettingsSection(title: "Auto-advance") {
                autoAdvance
            }
        }
        .animation(PanelMotion.fade, value: settings.manualWordModeEnabled)
        .animation(PanelMotion.fade, value: settings.keepReadTextVisible)
        .animation(PanelMotion.fade, value: settings.autoAdvanceEnabled)
    }

    // Shown but unavailable rather than hidden, so it is clear where the
    // option went and why.
    @ViewBuilder
    private var autoAdvance: some View {
        if settings.manualWordModeEnabled {
            PanelRows {
                UnavailableRow(title: "Auto-advance", symbol: "timer", reason: Self.wordModeConflict)
            }
        } else {
            PanelRows {
                SwitchRow(title: "Auto-advance", symbol: "timer", color: PanelColor.orange,
                          isOn: Binding(get: { settings.autoAdvanceEnabled },
                                        set: { settings.setAutoAdvance($0) }))
                if settings.autoAdvanceEnabled {
                    RowDivider()
                    PanelSlider(title: "Speed", symbol: "speedometer",
                                value: $settings.autoAdvanceSeconds,
                                range: 0.5...10.0, step: 0.5,
                                display: String(format: "%.1f s", settings.autoAdvanceSeconds))
                        .padding(12)
                }
            }
        }
    }

    /// Word-by-word with every read line kept open: no rolling window.
    private var keepsAllReadText: Bool {
        settings.manualWordModeEnabled && settings.keepReadTextVisible
    }

    private var wordModeCaption: String {
        settings.keepReadTextVisible
            ? "Click to reveal each word. Everything you have read stays visible."
            : "Click to reveal each word; completed lines stack up to your visible lines, "
                + "then scroll. Move the cursor up to re-read."
    }
}

// MARK: - Selection

struct SelectionSettingsPage: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        SettingsPage {
            SettingsSection(title: "Selecting") {
                PanelRows {
                    SwitchRow(title: "Option-drag to select an area", symbol: "rectangle.dashed",
                              color: PanelColor.blue,
                              caption: settings.dragSelectEnabled ? "Underline colour" : nil,
                              isOn: $settings.dragSelectEnabled)
                    if settings.dragSelectEnabled {
                        ColorSwatches(presets: SwatchPresets.squiggle,
                                      current: settings.squiggleColor,
                                      pick: settings.setSquiggleColor, label: "Underline")
                            .transition(.opacity)
                    }
                    RowDivider()
                    SwitchRow(title: "Preview paragraph while holding ⌘", symbol: "eye.fill",
                              color: PanelColor.teal, isOn: $settings.hoverPreviewEnabled)
                }
            }
            SettingsSection(title: "Paragraphs") {
                SliderCard {
                    PanelSlider(title: "Paragraph size", symbol: "text.justify",
                                value: $settings.paragraphBreakSensitivity,
                                range: 1.0...5.0, step: 0.1,
                                display: String(format: "%.1f×", settings.paragraphBreakSensitivity))
                }
            }
            SettingsSection(title: "Troubleshooting") {
                PanelRows {
                    SwitchRow(title: "Show paragraph outlines with ⇧", symbol: "ladybug.fill",
                              color: PanelColor.gray, isOn: $settings.debugOverlayEnabled)
                }
            }
        }
        .animation(PanelMotion.fade, value: settings.dragSelectEnabled)
    }
}

// MARK: - Font

struct FontSettingsPage: View {
    @ObservedObject var settings: AppSettings

    @State private var fontInstalled = FontInstaller.isInstalled()
    @State private var fontError: String?
    @State private var styleCopied = false

    var body: some View {
        SettingsPage {
            SettingsSection(title: "In Slit") {
                PanelRows {
                    SwitchRow(title: "OpenDyslexic", symbol: "textformat", color: PanelColor.teal,
                              caption: "Slit's own text and the text in the reading slit.",
                              isOn: $settings.dyslexicFontEnabled)
                    if settings.dyslexicFontEnabled {
                        RowDivider()
                        SwitchRow(title: "Full page", symbol: "doc.text.fill", color: PanelColor.teal,
                                  isOn: $settings.dyslexicFullPageMode)
                    }
                }
            }
            SettingsSection(title: "Everywhere else") {
                PanelRows {
                    PanelRow(title: "Use in other apps", symbol: "square.and.arrow.down.fill",
                             color: PanelColor.green, caption: installCaption) {
                        PillButton(title: fontInstalled ? "Remove" : "Install",
                                   prominent: !fontInstalled, perform: toggleFontInstall)
                    }
                    RowDivider()
                    PanelRow(title: "Websites", symbol: "globe", color: PanelColor.blue,
                             caption: "Sets every website in OpenDyslexic. Install the font above, "
                                + "add a style extension such as Stylus to your browser, create a "
                                + "style that applies to all sites, and paste.") {
                        PillButton(title: styleCopied ? "Copied" : "Copy Style",
                                   perform: copyBrowserStyle)
                    }
                }
            }
        }
        .animation(PanelMotion.fade, value: settings.dyslexicFontEnabled)
        .animation(PanelMotion.fade, value: fontInstalled)
    }

    private var installCaption: String {
        if let fontError { return fontError }
        return fontInstalled
            ? "Installed. Choose OpenDyslexic as the font in Pages, Notes, Word or your editor. "
                + "Apps that were already open may need reopening."
            : "Adds OpenDyslexic to your Mac's fonts, so any app can use it."
    }

    private func toggleFontInstall() {
        do {
            if fontInstalled {
                try FontInstaller.remove()
            } else {
                try FontInstaller.install()
            }
            fontError = nil
        } catch {
            fontError = "Couldn't \(fontInstalled ? "remove" : "install") the font: \(error.localizedDescription)"
        }
        fontInstalled = FontInstaller.isInstalled()
    }

    private func copyBrowserStyle() {
        let pasteboard = NSPasteboard.general
        pasteboard.clearContents()
        pasteboard.setString(FontInstaller.browserStyle, forType: .string)
        styleCopied = true
        Task {
            try? await Task.sleep(for: .seconds(2))
            styleCopied = false
        }
    }
}

// MARK: - Shortcuts

struct ShortcutsSettingsPage: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        SettingsPage {
            SettingsSection(title: "Keys and clicks") {
                PanelRows {
                    ForEach(Array(shortcuts.enumerated()), id: \.offset) { index, shortcut in
                        if index > 0 { RowDivider(inset: 12) }
                        PanelRow(title: shortcut.label) {
                            Keycaps(keys: shortcut.keys)
                        }
                    }
                }
            }
        }
    }

    private var shortcuts: [(label: String, keys: [String])] {
        var list: [(label: String, keys: [String])] = [
            ("Enter selection", ["hold", "⌘"]),
            ("Select paragraph", ["⌘", "click"]),
        ]
        if settings.dragSelectEnabled { list.append(("Draw region", ["⌥", "drag"])) }
        list.append(("Next / previous line", ["↑", "↓"]))
        if settings.manualWordModeEnabled {
            list.append(("Reveal next word", ["click"]))
            list.append(("Skip line (at line end)", ["click"]))
        } else {
            list.append(("Advance", ["click"]))
        }
        list.append(("Dismiss", ["esc"]))
        return list
    }
}

/// Keys drawn as small rounded caps.
private struct Keycaps: View {
    let keys: [String]

    var body: some View {
        HStack(spacing: 4) {
            ForEach(keys.indices, id: \.self) { index in
                Text(keys[index])
                    .slitFont(11, .semibold)
                    .foregroundStyle(SlitPalette.ink)
                    .padding(.horizontal, 8)
                    .frame(height: 22)
                    .background(RoundedRectangle(cornerRadius: 6, style: .continuous).fill(PanelColor.track))
                    .overlay(
                        RoundedRectangle(cornerRadius: 6, style: .continuous)
                            .strokeBorder(PanelColor.groupBorder, lineWidth: 1)
                    )
            }
        }
    }
}

// MARK: - Updates

struct UpdatesSettingsPage: View {
    @ObservedObject var updater: Updater

    var body: some View {
        SettingsPage {
            SettingsSection(title: "Updates") {
                if updater.isAvailable {
                    PanelRows {
                        PanelRow(title: "Version \(Updater.currentVersion)",
                                 symbol: "arrow.down.circle.fill", color: PanelColor.green,
                                 caption: updater.status.message.isEmpty ? nil : updater.status.message) {
                            UpdateButtonsRow(updater: updater)
                        }
                        if let progress = updater.status.progress {
                            ProgressView(value: progress)
                                .progressViewStyle(.linear)
                                .tint(SlitPalette.accent)
                                .padding(.leading, 44)
                                .padding(.trailing, 12)
                                .padding(.bottom, 10)
                                .transition(.opacity)
                        }
                        RowDivider()
                        SwitchRow(title: "Check automatically", symbol: "clock.arrow.circlepath",
                                  color: PanelColor.teal, isOn: $updater.automaticallyChecks)
                    }
                } else {
                    PanelRows {
                        UnavailableRow(title: "Check for updates", symbol: "arrow.down.circle.fill",
                                       reason: "Only in the packaged app")
                    }
                }
            }
        }
        .animation(PanelMotion.fade, value: updater.status)
        .animation(PanelMotion.fade, value: updater.awaitingChoice)
    }
}

// MARK: - About

struct AboutSettingsPage: View {
    var body: some View {
        SettingsPage {
            SettingsSection(title: "About") {
                PanelGroup {
                    HStack(spacing: 14) {
                        LogoView(size: 44)
                        VStack(alignment: .leading, spacing: 3) {
                            Text("Slit")
                                .slitFont(16, .bold)
                                .foregroundStyle(SlitPalette.ink)
                            Text("Version \(Updater.currentVersion)  ·  macOS reading focus tool")
                                .slitFont(12)
                                .foregroundStyle(SlitPalette.inkSoft)
                        }
                        Spacer()
                    }
                    .padding(14)
                }
            }
        }
    }
}

// MARK: - Swatches

enum SwatchPresets {
    static let highlight: [(name: String, color: Color)] = [
        ("White", Color(red: 1.0, green: 1.0, blue: 1.0)),
        ("Amber", Color(red: 1.0, green: 0.85, blue: 0.3)),
        ("Peach", Color(red: 1.0, green: 0.55, blue: 0.3)),
        ("Red", Color(red: 1.0, green: 0.4, blue: 0.4)),
        ("Pink", Color(red: 1.0, green: 0.45, blue: 0.75)),
        ("Purple", Color(red: 0.7, green: 0.45, blue: 1.0)),
        ("Blue", Color(red: 0.4, green: 0.6, blue: 1.0)),
        ("Cyan", Color(red: 0.3, green: 0.85, blue: 0.95)),
        ("Green", Color(red: 0.4, green: 0.85, blue: 0.55)),
    ]

    static let squiggle: [(name: String, color: Color)] = [
        ("Grey", Color(red: 0.55, green: 0.55, blue: 0.55)),
        ("Red", Color(red: 1.0, green: 0.3, blue: 0.3)),
        ("Amber", Color(red: 0.95, green: 0.7, blue: 0.2)),
        ("Blue", Color(red: 0.3, green: 0.55, blue: 1.0)),
        ("Green", Color(red: 0.3, green: 0.75, blue: 0.45)),
        ("Purple", Color(red: 0.65, green: 0.45, blue: 1.0)),
    ]
}
