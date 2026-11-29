import SwiftUI

/// Where the squiggle under one line sits, how big it is, and its shape.
///
/// Everything scales with the line's height, which follows the font size, so
/// small print gets a fine squiggle and headings a bolder one. The squiggle
/// also shrinks to fit the gap above the next line, so it never runs over text.
enum AreaUnderline {
    /// One line's squiggle: its frame and the stroke drawn in it.
    struct Band: Equatable {
        let rect: CGRect
        let thickness: CGFloat
        /// Length of one full up-and-down of the wave.
        let wavelength: CGFloat

        /// How far the wave rises above and dips below its centre line.
        var amplitude: CGFloat { max(0, (rect.height - thickness) / 2) }
    }

    /// Sizes as a fraction of the line's height, with limits so tiny or huge
    /// text still gets a readable squiggle.
    private enum Scale {
        static let gap = (fraction: 0.08, min: 1.0, max: 4.0)
        static let thickness = (fraction: 0.075, min: 1.0, max: 3.0)
        static let amplitude = (fraction: 0.065, min: 0.75, max: 3.0)
        static let wavelength = (fraction: 0.55, min: 6.0, max: 26.0)
        /// Space always left between the squiggle and the line below.
        static let clearance: CGFloat = 1
        /// The thinnest stroke still worth drawing when squeezed.
        static let minThickness: CGFloat = 0.6
    }

    private static func scaled(
        _ height: CGFloat, _ scale: (fraction: Double, min: Double, max: Double)
    ) -> CGFloat {
        CGFloat(min(scale.max, max(scale.min, Double(height) * scale.fraction)))
    }

    /// The squiggle's band under `line`, ignoring any neighbours.
    static func rect(under line: CGRect) -> CGRect {
        band(under: line).rect
    }

    /// The squiggle under `line`, sized to its text and squeezed if needed so
    /// it stays above the nearest line below it in `others`.
    static func band(under line: CGRect, avoiding others: [CGRect] = []) -> Band {
        let height = line.height
        var gap = scaled(height, Scale.gap)
        var thickness = scaled(height, Scale.thickness)
        var amplitude = scaled(height, Scale.amplitude)
        let wavelength = scaled(height, Scale.wavelength)

        if let room = room(below: line, among: others) {
            let needed = gap + thickness + amplitude * 2
            let usable = max(0, room - Scale.clearance)
            if needed > usable {
                let factor = usable / needed
                gap *= factor
                amplitude *= factor
                thickness = max(Scale.minThickness, thickness * factor)
                // A stroke this thin can still overflow a gap this small;
                // flatten the wave rather than touch the next line.
                amplitude = min(amplitude, max(0, (usable - gap - thickness) / 2))
            }
        }

        return Band(
            rect: CGRect(
                x: line.minX, y: line.maxY + gap,
                width: line.width, height: amplitude * 2 + thickness
            ),
            thickness: thickness,
            wavelength: wavelength
        )
    }

    /// Distance from the bottom of `line` to the top of the closest line
    /// below it that shares some of its width, or nil if there is none.
    private static func room(below line: CGRect, among others: [CGRect]) -> CGFloat? {
        others
            .filter { $0 != line && $0.minY > line.midY }
            .filter { $0.minX < line.maxX && $0.maxX > line.minX }
            .map { $0.minY - line.maxY }
            .min()
    }

    /// A wave across `rect`, from its left edge to its right edge, with the
    /// stroke and wavelength of `band`.
    ///
    /// The number of half-waves is rounded so the wave always ends exactly at
    /// the right edge, and is at least two so even a tiny line rises and falls.
    static func squiggle(in rect: CGRect, band: Band) -> Path {
        let halfWaves = max(2, Int((rect.width / (band.wavelength / 2)).rounded()))
        let step = rect.width / CGFloat(halfWaves)
        let amplitude = max(0, (rect.height - band.thickness) / 2)
        // A quadratic curve peaks halfway to its control point, so the control
        // sits at twice the amplitude.
        let reach = amplitude * 2

        return Path { path in
            path.move(to: CGPoint(x: rect.minX, y: rect.midY))
            for index in 0..<halfWaves {
                let startX = rect.minX + CGFloat(index) * step
                let direction: CGFloat = index.isMultiple(of: 2) ? -1 : 1
                path.addQuadCurve(
                    to: CGPoint(x: startX + step, y: rect.midY),
                    control: CGPoint(x: startX + step / 2, y: rect.midY + direction * reach)
                )
            }
        }
    }
}
