import SwiftUI

// MARK: - Segmented toggle matching the web page

struct SegmentedToggle<Value: Hashable>: View {
    let options: [(String, Value)]
    @Binding var selection: Value

    private static var bg: Color { SlitPalette.bg }
    private static var bgSoft: Color { SlitPalette.bgSoft }
    private static var ink: Color { SlitPalette.ink }
    private static var inkSoft: Color { SlitPalette.inkSoft }
    private static var rule: Color { SlitPalette.rule }

    var body: some View {
        HStack(spacing: 2) {
            ForEach(options.indices, id: \.self) { i in
                let opt = options[i]
                let on = opt.1 == selection
                Button {
                    withAnimation(.easeInOut(duration: 0.18)) {
                        selection = opt.1
                    }
                } label: {
                    Text(opt.0)
                        .font(.system(size: 12, weight: .bold))
                        .foregroundStyle(on ? Self.bg : Self.inkSoft)
                        .frame(maxWidth: .infinity)
                        .padding(.vertical, 7)
                        .background(
                            RoundedRectangle(cornerRadius: 6)
                                .fill(on ? Self.ink : Color.clear)
                        )
                }
                .buttonStyle(.plain)
            }
        }
        .padding(2)
        .background(
            RoundedRectangle(cornerRadius: 8)
                .fill(Self.bg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 8)
                .strokeBorder(Self.rule, lineWidth: 1)
        )
    }
}

// MARK: - Slider that matches the web page

struct SlitSlider: View {
    let label: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let display: String

    private static var ink: Color { SlitPalette.ink }
    private static var inkSoft: Color { SlitPalette.inkSoft }
    private static var rule: Color { SlitPalette.rule }

    var body: some View {
        VStack(spacing: 0) {
            Self.rule.frame(height: 1)
            VStack(alignment: .leading, spacing: 10) {
                HStack {
                    Text(label)
                        .font(.system(size: 14, weight: .semibold))
                        .foregroundStyle(Self.ink)
                    Spacer()
                    Text(display)
                        .font(.system(size: 12, weight: .bold))
                        .monospacedDigit()
                        .foregroundStyle(Self.inkSoft)
                }
                Slider(value: $value, in: range, step: step)
                    .tint(SlitPalette.accent)
                    .controlSize(.small)
            }
            .padding(.vertical, 14)
        }
    }
}
