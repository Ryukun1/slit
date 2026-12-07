import SwiftUI

/// A row of icon tabs in a rounded tray, for the top of Settings.
struct SettingsTabBar: View {
    @Binding var selection: SettingsTab

    @Namespace private var highlight

    var body: some View {
        HStack(spacing: 4) {
            ForEach(SettingsTab.allCases) { tab in
                SettingsTabButton(
                    tab: tab, isSelected: tab == selection, highlight: highlight
                ) {
                    withAnimation(.spring(response: 0.3, dampingFraction: 0.85)) {
                        selection = tab
                    }
                }
            }
        }
        .padding(5)
        .background(RoundedRectangle(cornerRadius: 14).fill(SlitPalette.bgSoft))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(SlitPalette.rule, lineWidth: 1))
        .padding(.top, 20)
    }
}

private struct SettingsTabButton: View {
    let tab: SettingsTab
    let isSelected: Bool
    let highlight: Namespace.ID
    let action: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            VStack(spacing: 5) {
                Image(systemName: tab.symbol)
                    .font(.system(size: 16, weight: .medium))
                    .frame(height: 20)
                Text(tab.title)
                    .font(.system(size: 10, weight: .semibold))
            }
            .foregroundStyle(isSelected ? SlitPalette.accent : (hovering ? SlitPalette.ink : SlitPalette.inkSoft))
            .frame(maxWidth: .infinity)
            .padding(.vertical, 9)
            .background {
                if isSelected {
                    RoundedRectangle(cornerRadius: 10)
                        .fill(SlitPalette.accent.opacity(0.14))
                        .overlay(
                            RoundedRectangle(cornerRadius: 10)
                                .strokeBorder(SlitPalette.accent.opacity(0.35), lineWidth: 1)
                        )
                        .matchedGeometryEffect(id: "tab", in: highlight)
                }
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .help(tab.title)
        .accessibilityLabel(tab.title)
        .accessibilityAddTraits(isSelected ? .isSelected : [])
    }
}
