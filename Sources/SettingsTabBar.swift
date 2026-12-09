import SwiftUI

/// A row of icon tabs in a rounded tray, for the top of Settings. The
/// chosen tab sits on a gold pill that slides across, like the panel's
/// Dim/Blur switch.
struct SettingsTabBar: View {
    @Binding var selection: SettingsTab

    @Namespace private var highlight

    var body: some View {
        HStack(spacing: 2) {
            ForEach(SettingsTab.allCases) { tab in
                SettingsTabButton(
                    tab: tab, isSelected: tab == selection, highlight: highlight
                ) {
                    selection = tab
                }
            }
        }
        .padding(4)
        .background(RoundedRectangle(cornerRadius: 14, style: .continuous).fill(PanelColor.group))
        .overlay(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .strokeBorder(PanelColor.groupBorder, lineWidth: 1)
        )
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
            VStack(spacing: 4) {
                Image(systemName: tab.symbol)
                    .font(.system(size: 14, weight: .semibold))
                    .frame(height: 18)
                Text(tab.title)
                    .slitFont(10, .semibold)
            }
            .foregroundStyle(foreground)
            .frame(maxWidth: .infinity)
            .padding(.vertical, 8)
            .background {
                if isSelected {
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(SlitPalette.accent)
                        .matchedGeometryEffect(id: "tab", in: highlight)
                } else if hovering {
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(PanelColor.hover)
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

    private var foreground: Color {
        if isSelected { return SlitPalette.bg }
        return hovering ? SlitPalette.ink : SlitPalette.inkSoft
    }
}
