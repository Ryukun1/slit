import SwiftUI

// The look shared by the menu-bar panel and Settings: rounded cards on a
// warm dark gradient, coloured icon badges, gold switches and a sliding gold
// thumb.

// MARK: - Colours

/// Slit's warm dark base, with a distinct colour for each row's badge so
/// rows are easy to tell apart at a glance.
enum PanelColor {
    static let background = LinearGradient(
        colors: [Color(red: 0.13, green: 0.125, blue: 0.12), SlitPalette.bg],
        startPoint: .top, endPoint: .bottom
    )
    static let group = Color.white.opacity(0.05)
    static let groupBorder = Color.white.opacity(0.07)
    static let track = Color.white.opacity(0.07)
    static let hover = Color.white.opacity(0.07)

    static let indigo = Color(red: 0.42, green: 0.40, blue: 0.95)
    static let orange = Color(red: 0.96, green: 0.58, blue: 0.22)
    static let teal = Color(red: 0.18, green: 0.70, blue: 0.68)
    static let blue = Color(red: 0.27, green: 0.55, blue: 0.98)
    static let pink = Color(red: 0.93, green: 0.36, blue: 0.58)
    static let green = Color(red: 0.30, green: 0.75, blue: 0.45)
    static let red = Color(red: 0.92, green: 0.33, blue: 0.30)
    static let gray = Color(red: 0.50, green: 0.50, blue: 0.54)
}

/// The spring every sliding thumb and pill uses.
enum PanelMotion {
    static let slide = Animation.spring(response: 0.28, dampingFraction: 0.82)
    static let fade = Animation.easeInOut(duration: 0.2)
}

// MARK: - Sizes

/// Row sizes: compact in the panel, roomier in Settings.
struct RowMetrics {
    var titleSize: CGFloat
    var verticalPadding: CGFloat
    var switchSize: ControlSize

    static let compact = RowMetrics(titleSize: 13, verticalPadding: 6, switchSize: .mini)
    static let regular = RowMetrics(titleSize: 13, verticalPadding: 9, switchSize: .small)
}

private struct RowMetricsKey: EnvironmentKey {
    static let defaultValue = RowMetrics.compact
}

extension EnvironmentValues {
    var rowMetrics: RowMetrics {
        get { self[RowMetricsKey.self] }
        set { self[RowMetricsKey.self] = newValue }
    }
}

// MARK: - Cards

/// A rounded section that rows sit in.
struct PanelGroup<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        content
            .frame(maxWidth: .infinity)
            .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(PanelColor.group))
            .overlay(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .strokeBorder(PanelColor.groupBorder, lineWidth: 1)
            )
    }
}

/// A card's rows, stacked with dividers drawn by the rows themselves.
struct PanelRows<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        PanelGroup {
            VStack(spacing: 0) { content }
                .padding(.vertical, 4)
        }
    }
}

/// A small heading above a card.
struct SectionTitle: View {
    let text: String

    var body: some View {
        Text(text)
            .slitFont(11, .semibold)
            .foregroundStyle(SlitPalette.inkSoft)
            .padding(.leading, 4)
            .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// A small coloured rounded square holding a white symbol.
struct IconBadge: View {
    let symbol: String
    let color: Color

    var body: some View {
        Image(systemName: symbol)
            .font(.system(size: 11, weight: .semibold))
            .foregroundStyle(.white)
            .frame(width: 22, height: 22)
            .background(
                RoundedRectangle(cornerRadius: 6, style: .continuous)
                    .fill(color.gradient)
            )
    }
}

/// A hairline between rows, starting after the badges.
struct RowDivider: View {
    var inset: CGFloat = 44

    var body: some View {
        Rectangle()
            .fill(PanelColor.groupBorder)
            .frame(height: 1)
            .padding(.leading, inset)
    }
}

// MARK: - Rows

/// A badge, a title (and maybe a caption under it) and whatever goes on the
/// right.
struct PanelRow<Trailing: View>: View {
    let title: String
    var symbol: String?
    var color: Color = PanelColor.gray
    var caption: String?
    var dimmed = false
    @ViewBuilder let trailing: Trailing

    @Environment(\.rowMetrics) private var metrics

    var body: some View {
        HStack(spacing: 10) {
            if let symbol {
                IconBadge(symbol: symbol, color: dimmed ? PanelColor.gray : color)
                    .opacity(dimmed ? 0.6 : 1)
            }
            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                    .slitFont(metrics.titleSize)
                    .foregroundStyle(dimmed ? SlitPalette.inkSoft : SlitPalette.ink)
                    .lineLimit(1)
                if let caption {
                    Text(caption)
                        .slitFont(11)
                        .foregroundStyle(SlitPalette.inkSoft)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            Spacer(minLength: 8)
            trailing
        }
        .padding(.horizontal, 12)
        .padding(.vertical, metrics.verticalPadding)
    }
}

/// A badge, a name and a gold switch, all on one line.
struct SwitchRow: View {
    let title: String
    let symbol: String
    let color: Color
    var caption: String?
    @Binding var isOn: Bool

    @Environment(\.rowMetrics) private var metrics

    var body: some View {
        PanelRow(title: title, symbol: symbol, color: color, caption: caption) {
            Toggle(title, isOn: Binding(
                get: { isOn },
                set: { value in withAnimation(PanelMotion.fade) { isOn = value } }
            ))
            .labelsHidden()
            .toggleStyle(.switch)
            .controlSize(metrics.switchSize)
            .tint(SlitPalette.accent)
        }
    }
}

/// A setting that can't be used with the current choices: dimmed, with the
/// reason where its control would be.
struct UnavailableRow: View {
    let title: String
    let symbol: String
    let reason: String

    var body: some View {
        PanelRow(title: title, symbol: symbol, dimmed: true) {
            Text(reason)
                .slitFont(11)
                .foregroundStyle(SlitPalette.inkSoft)
                .multilineTextAlignment(.trailing)
                .fixedSize(horizontal: false, vertical: true)
        }
        .accessibilityElement(children: .combine)
    }
}

/// A badge and a name that act like a menu item, lighting up on hover.
struct ActionRow<Trailing: View>: View {
    let title: String
    let symbol: String
    let color: Color
    let perform: () -> Void
    @ViewBuilder let trailing: Trailing

    @State private var hovering = false

    var body: some View {
        Button(action: perform) {
            PanelRow(title: title, symbol: symbol, color: color) { trailing }
                .background(
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .fill(hovering ? PanelColor.hover : .clear)
                        .padding(.horizontal, 4)
                )
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
    }
}

extension ActionRow where Trailing == ShortcutHint {
    init(title: String, symbol: String, color: Color, shortcut: String? = nil,
         perform: @escaping () -> Void) {
        self.init(title: title, symbol: symbol, color: color, perform: perform) {
            ShortcutHint(text: shortcut)
        }
    }
}

/// A menu-style key hint such as "⌘,".
struct ShortcutHint: View {
    let text: String?

    var body: some View {
        if let text {
            Text(text)
                .slitFont(11)
                .foregroundStyle(SlitPalette.inkSoft)
        }
    }
}

/// A muted explanation inside a card, lined up with the row titles.
struct RowCaption: View {
    let text: String

    var body: some View {
        Text(text)
            .slitFont(11)
            .foregroundStyle(SlitPalette.inkSoft)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.leading, 44)
            .padding(.trailing, 12)
            .padding(.bottom, 8)
    }
}

// MARK: - Controls

/// A choice of two or more, as a full-width track with a sliding gold thumb.
struct SlidingPicker<Value: Hashable>: View {
    struct Option {
        let value: Value
        let title: String
        var symbol: String?
    }

    let options: [Option]
    @Binding var selection: Value

    @Namespace private var thumb

    var body: some View {
        HStack(spacing: 0) {
            ForEach(options.indices, id: \.self) { index in
                segment(options[index])
            }
        }
        .padding(3)
        .background(Capsule().fill(PanelColor.track))
    }

    private func segment(_ option: Option) -> some View {
        let isOn = option.value == selection
        return Button {
            withAnimation(PanelMotion.slide) { selection = option.value }
        } label: {
            HStack(spacing: 6) {
                if let symbol = option.symbol {
                    Image(systemName: symbol)
                        .font(.system(size: 11, weight: .semibold))
                }
                Text(option.title)
                    .slitFont(12, .semibold)
            }
            .foregroundStyle(isOn ? SlitPalette.bg : SlitPalette.inkSoft)
            .frame(maxWidth: .infinity)
            .frame(height: 28)
            .background {
                if isOn {
                    Capsule()
                        .fill(SlitPalette.accent)
                        .matchedGeometryEffect(id: "thumb", in: thumb)
                }
            }
            .contentShape(Capsule())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(isOn ? .isSelected : [])
    }
}

extension SlidingPicker where Value == OverlayStyle {
    /// Dim or Blur.
    init(overlayStyle: Binding<OverlayStyle>) {
        self.init(
            options: OverlayStyle.allCases.map { Option(value: $0, title: $0.label, symbol: $0.icon) },
            selection: overlayStyle
        )
    }
}

/// A slider with its name and value above it. Moves smoothly and snaps to
/// `step`, without tick marks.
struct PanelSlider: View {
    let title: String
    let symbol: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let display: String

    var body: some View {
        VStack(spacing: 6) {
            HStack(spacing: 6) {
                Image(systemName: symbol)
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(SlitPalette.accent)
                    .frame(width: 14)
                Text(title)
                    .slitFont(12, .medium)
                    .foregroundStyle(SlitPalette.ink)
                Spacer()
                Text(display)
                    .slitFont(11, .semibold)
                    .monospacedDigit()
                    .foregroundStyle(SlitPalette.ink)
                    .padding(.horizontal, 7)
                    .padding(.vertical, 2)
                    .background(Capsule().fill(PanelColor.track))
            }
            Slider(
                value: Binding(
                    get: { value },
                    set: { value = (($0 / step).rounded() * step).clamped(to: range) }
                ),
                in: range
            )
            .tint(SlitPalette.accent)
            .controlSize(.small)
            .labelsHidden()
            .accessibilityLabel(title)
        }
    }
}

/// A rounded button: gold when it is the main choice, quiet otherwise.
struct PillButton: View {
    let title: String
    var prominent = false
    var tint: Color = SlitPalette.accent
    let perform: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: perform) {
            Text(title)
                .slitFont(11, .semibold)
                .foregroundStyle(prominent ? SlitPalette.bg : SlitPalette.ink)
                .padding(.horizontal, 11)
                .frame(height: 24)
                .background(Capsule().fill(fill))
                .contentShape(Capsule())
        }
        .buttonStyle(.plain)
        .fixedSize()
        .onHover { hovering = $0 }
    }

    private var fill: Color {
        if prominent { return hovering ? tint.opacity(0.85) : tint }
        return hovering ? Color.white.opacity(0.13) : PanelColor.track
    }
}

/// A short warning or update line with one button.
struct PanelNotice: View {
    let text: String
    let symbol: String
    let tint: Color
    let button: String
    let perform: () -> Void

    var body: some View {
        HStack(spacing: 10) {
            Image(systemName: symbol)
                .font(.system(size: 14))
                .foregroundStyle(tint)
            Text(text)
                .slitFont(12, .medium)
                .foregroundStyle(SlitPalette.ink)
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 6)
            PillButton(title: button, prominent: true, tint: tint, perform: perform)
        }
        .padding(10)
        .tintedCard(tint)
        .transition(.opacity.combined(with: .move(edge: .top)))
    }
}

extension View {
    /// A card washed with `tint`, for notices and updates.
    func tintedCard(_ tint: Color) -> some View {
        background(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .fill(tint.opacity(0.12))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .strokeBorder(tint.opacity(0.25), lineWidth: 1)
        )
    }
}

// MARK: - Colour swatches

/// A row of colour dots; the chosen one gets a gold ring.
struct ColorSwatches: View {
    let presets: [(name: String, color: Color)]
    let current: Color
    let pick: (Color) -> Void
    var label: String?

    var body: some View {
        HStack(spacing: 9) {
            ForEach(presets.indices, id: \.self) { index in
                swatch(presets[index])
            }
            Spacer(minLength: 0)
        }
        .padding(.leading, 44)
        .padding(.trailing, 12)
        .padding(.bottom, 10)
    }

    private func swatch(_ preset: (name: String, color: Color)) -> some View {
        let selected = Self.approxEqual(preset.color, current)
        return Button {
            withAnimation(PanelMotion.slide) { pick(preset.color) }
        } label: {
            Circle()
                .fill(preset.color)
                .frame(width: 20, height: 20)
                .padding(3)
                .overlay(
                    Circle().strokeBorder(
                        selected ? SlitPalette.accent : PanelColor.groupBorder,
                        lineWidth: selected ? 2 : 1
                    )
                )
                .scaleEffect(selected ? 1.08 : 1)
        }
        .buttonStyle(.plain)
        .help(preset.name)
        .accessibilityLabel(label.map { "\($0) \(preset.name)" } ?? preset.name)
        .accessibilityAddTraits(selected ? .isSelected : [])
    }

    private static func approxEqual(_ a: Color, _ b: Color) -> Bool {
        guard
            let an = NSColor(a).usingColorSpace(.sRGB),
            let bn = NSColor(b).usingColorSpace(.sRGB)
        else { return false }
        return abs(an.redComponent - bn.redComponent) < 0.04
            && abs(an.greenComponent - bn.greenComponent) < 0.04
            && abs(an.blueComponent - bn.blueComponent) < 0.04
    }
}
