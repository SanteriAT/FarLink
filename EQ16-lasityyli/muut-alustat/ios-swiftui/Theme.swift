import SwiftUI

/// Väriteema (samat 7 teemaa kuin Android-versiossa). Kaikki teemat ovat tummia.
public struct ColorTheme: Identifiable, Equatable {
    public let id: Int
    public let nameKey: String
    public let bgTop: Color, bgBottom: Color
    /// Pääkorostus, toinen korostus (liukuvärin loppu) ja kolmas (varoituspainikkeet).
    public let accent: Color, accent2: Color, accent3: Color
    /// Taustalla leijuvat värivalot.
    public let blobs: [Color]
    public let dialogTop: Color, dialogBottom: Color

    public var name: String { L(nameKey) }
    /// Taajuuskäyrän liukuvärin loppupää.
    public var curveEnd: Color { blobs[2] }
}

public extension Color {
    init(hex: UInt32, alpha: Double = 1) {
        self.init(.sRGB, red: Double((hex >> 16) & 0xFF) / 255, green: Double((hex >> 8) & 0xFF) / 255,
                  blue: Double(hex & 0xFF) / 255, opacity: alpha)
    }
}

public enum Themes {
    public static let all: [ColorTheme] = [
        theme(0, "theme_aurora", 0x070B1C, 0x160A2E, 0x5EE7FF, 0xA77BFF, 0xFF6FB1, [0x22C3FF, 0x8A4DFF, 0xFF4FA0, 0x3D5BFF], 0x271D47, 0x120E2A),
        theme(1, "theme_sunset", 0x170809, 0x2A0E1E, 0xFFB45E, 0xFF5E8A, 0xFF7A59, [0xFF8A3D, 0xFF3D6E, 0xB13DFF, 0xFF5A2E], 0x3A1A24, 0x1E0B12),
        theme(2, "theme_ocean", 0x03121A, 0x061D33, 0x4DF0D0, 0x4D8BFF, 0xFF7A9C, [0x1FD1C1, 0x2A6BFF, 0x00A3FF, 0x3DFFB0], 0x102C3D, 0x07161F),
        theme(3, "theme_forest", 0x05130C, 0x0E2016, 0x7CF29C, 0x3DD6C8, 0xFF8A6B, [0x2EE68A, 0x1F9F7A, 0xB8E62E, 0x2E8AE6], 0x16301F, 0x0A1710),
        theme(4, "theme_amethyst", 0x10061C, 0x22082C, 0xD08CFF, 0xFF7AD9, 0xFF6F8E, [0xA04DFF, 0xFF4DC4, 0x6A4DFF, 0xE04DFF], 0x2E1640, 0x170A21),
        theme(5, "theme_gold", 0x110C04, 0x1F1408, 0xFFD36E, 0xFF9E4D, 0xFF6F6F, [0xFFB800, 0xFF7A00, 0xFFD84D, 0xB86E00], 0x33260F, 0x1A1208),
        theme(6, "theme_graphite", 0x0A0B0F, 0x17191F, 0xE4E8F0, 0x98A3B8, 0xFF7A85, [0x6B7488, 0x3A4255, 0x8A93A6, 0x4A5368], 0x262A33, 0x14161B),
    ]

    private static func theme(_ id: Int, _ key: String, _ t: UInt32, _ b: UInt32, _ a1: UInt32, _ a2: UInt32, _ a3: UInt32,
                              _ blobs: [UInt32], _ dt: UInt32, _ db: UInt32) -> ColorTheme {
        ColorTheme(id: id, nameKey: key, bgTop: Color(hex: t), bgBottom: Color(hex: b), accent: Color(hex: a1),
                   accent2: Color(hex: a2), accent3: Color(hex: a3), blobs: blobs.map { Color(hex: $0) },
                   dialogTop: Color(hex: dt), dialogBottom: Color(hex: db))
    }

    public static func at(_ i: Int) -> ColorTheme { all[min(max(i, 0), all.count - 1)] }
}

/// Lasityylin yhteiset värit.
public enum Glass {
    public static let text = Color.white
    public static let textDim = Color.white.opacity(0.70)
    public static let textFaint = Color.white.opacity(0.40)
    public static let hi = Color.white.opacity(0.18)
    public static let lo = Color.white.opacity(0.05)
    public static let stroke = Color.white.opacity(0.20)
    public static let ok = Color(hex: 0x4CE3A0)
    public static let warn = Color(hex: 0xFFC857)
    public static let error = Color(hex: 0xFF6F7D)
    public static let onAccent = Color(hex: 0x0A0E1F)
}

/// Tumma taustaliukuväri ja pehmeät värivalot.
public struct GlassBackground: View {
    let theme: ColorTheme
    public init(theme: ColorTheme) { self.theme = theme }
    public var body: some View {
        GeometryReader { g in
            ZStack {
                LinearGradient(colors: [theme.bgTop, theme.bgBottom], startPoint: .topLeading, endPoint: .bottomTrailing)
                blob(theme.blobs[0], 0.55, at: CGPoint(x: g.size.width * 0.15, y: g.size.height * 0.12), size: g.size.width * 1.1)
                blob(theme.blobs[1], 0.45, at: CGPoint(x: g.size.width * 0.95, y: g.size.height * 0.45), size: g.size.width * 1.2)
                blob(theme.blobs[2], 0.35, at: CGPoint(x: g.size.width * 0.2, y: g.size.height * 0.85), size: g.size.width * 1.1)
                blob(theme.blobs[3], 0.30, at: CGPoint(x: g.size.width * 0.85, y: g.size.height * 1.0), size: g.size.width)
            }
        }
        .ignoresSafeArea()
    }

    private func blob(_ c: Color, _ a: Double, at p: CGPoint, size: CGFloat) -> some View {
        Circle()
            .fill(RadialGradient(colors: [c.opacity(a), c.opacity(0)], center: .center, startRadius: 0, endRadius: size / 2))
            .frame(width: size, height: size)
            .position(p)
    }
}

/// Lasikortti.
public struct GlassCard<Content: View>: View {
    let content: Content
    var padding: CGFloat
    public init(padding: CGFloat = 18, @ViewBuilder _ content: () -> Content) {
        self.content = content(); self.padding = padding
    }
    public var body: some View {
        content
            .padding(padding)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 26, style: .continuous)
                    .fill(LinearGradient(colors: [Glass.hi, Glass.lo], startPoint: .topLeading, endPoint: .bottomTrailing))
            )
            .overlay(RoundedRectangle(cornerRadius: 26, style: .continuous).stroke(Glass.stroke, lineWidth: 1))
    }
}

/// Pilleripainike. selected = korostettu (liukuväri).
public struct Chip: View {
    let label: String
    let selected: Bool
    let theme: ColorTheme
    var big: Bool
    let action: () -> Void
    public init(_ label: String, selected: Bool = false, big: Bool = false, theme: ColorTheme, action: @escaping () -> Void) {
        self.label = label; self.selected = selected; self.theme = theme; self.big = big; self.action = action
    }
    public var body: some View {
        Button(action: action) {
            Text(label)
                .font(.system(size: big ? 16 : 14, weight: .medium))
                .lineLimit(1).minimumScaleFactor(0.7)
                .foregroundStyle(selected ? Glass.onAccent : Glass.text)
                .padding(.horizontal, 16).padding(.vertical, big ? 15 : 10)
                .frame(maxWidth: big ? .infinity : nil)
                .background(
                    Capsule().fill(selected
                        ? AnyShapeStyle(LinearGradient(colors: [theme.accent.opacity(0.85), theme.accent2.opacity(0.85)], startPoint: .leading, endPoint: .trailing))
                        : AnyShapeStyle(LinearGradient(colors: [Glass.hi, Glass.lo], startPoint: .topLeading, endPoint: .bottomTrailing)))
                )
                .overlay(Capsule().stroke(selected ? Color.clear : Glass.stroke, lineWidth: 1))
        }
        .buttonStyle(.plain)
    }
}

/// Taajuuskorjaimen kuvaaja: 16 vedettävää pistettä ja todellinen vaste ohuena viivana.
public struct EQGraph: View {
    @Binding var gains: [Double]
    /// Todellinen vaste (dB) näytepisteissä Curve.plotFreqs(); nil = ei näytetä.
    var response: [Double]?
    let theme: ColorTheme
    var editable: Bool
    var range: Double
    var onEdit: (([Double]) -> Void)?
    var onEditEnd: (([Double]) -> Void)?

    @State private var dragBand: Int?

    public init(gains: Binding<[Double]>, response: [Double]?, theme: ColorTheme, editable: Bool = true, range: Double = 12,
                onEdit: (([Double]) -> Void)? = nil, onEditEnd: (([Double]) -> Void)? = nil) {
        _gains = gains; self.response = response; self.theme = theme; self.editable = editable; self.range = range
        self.onEdit = onEdit; self.onEditEnd = onEditEnd
    }

    static let plot = Curve.plotFreqs()

    public var body: some View {
        GeometryReader { g in
            let w = g.size.width, h = g.size.height
            let labelH: CGFloat = 18
            let top: CGFloat = 10, bottom = h - labelH - 4
            let left: CGFloat = 18, right = w - 18
            let xBand: (Int) -> CGFloat = { i in left + (right - left) * CGFloat(i) / CGFloat(EQ.bands - 1) }
            let yOf: (Double) -> CGFloat = { db in
                let t = (min(max(db, -range), range) + range) / (2 * range)
                return bottom - (bottom - top) * CGFloat(t)
            }
            ZStack {
                Canvas { ctx, _ in
                    // ruudukko
                    for db in [-range, -range / 2, 0, range / 2, range] {
                        var p = Path(); p.move(to: CGPoint(x: left, y: yOf(db))); p.addLine(to: CGPoint(x: right, y: yOf(db)))
                        ctx.stroke(p, with: .color(.white.opacity(db == 0 ? 0.22 : 0.08)), style: StrokeStyle(lineWidth: 1, dash: db == 0 ? [4, 4] : []))
                    }
                    for i in 0..<EQ.bands {
                        var p = Path(); p.move(to: CGPoint(x: xBand(i), y: top)); p.addLine(to: CGPoint(x: xBand(i), y: bottom))
                        ctx.stroke(p, with: .color(.white.opacity(0.07)), lineWidth: 2)
                    }
                    // säätimien käyrä (pehmeä)
                    var curve = Path()
                    for i in 0..<EQ.bands {
                        let pt = CGPoint(x: xBand(i), y: yOf(gains[i]))
                        if i == 0 { curve.move(to: pt) } else {
                            let prev = CGPoint(x: xBand(i - 1), y: yOf(gains[i - 1]))
                            let mx = (prev.x + pt.x) / 2
                            curve.addCurve(to: pt, control1: CGPoint(x: mx, y: prev.y), control2: CGPoint(x: mx, y: pt.y))
                        }
                    }
                    var fill = curve
                    fill.addLine(to: CGPoint(x: xBand(EQ.bands - 1), y: bottom)); fill.addLine(to: CGPoint(x: xBand(0), y: bottom)); fill.closeSubpath()
                    ctx.fill(fill, with: .linearGradient(Gradient(colors: [theme.accent.opacity(0.22), theme.accent2.opacity(0.02)]),
                                                         startPoint: CGPoint(x: 0, y: top), endPoint: CGPoint(x: 0, y: bottom)))
                    let grad = Gradient(colors: [theme.accent, theme.accent2, theme.curveEnd])
                    ctx.stroke(curve, with: .color(theme.accent.opacity(0.25)), style: StrokeStyle(lineWidth: 9, lineCap: .round, lineJoin: .round))
                    ctx.stroke(curve, with: .linearGradient(grad, startPoint: CGPoint(x: left, y: 0), endPoint: CGPoint(x: right, y: 0)),
                               style: StrokeStyle(lineWidth: 3.5, lineCap: .round, lineJoin: .round))
                    // todellinen vaste: ohut viiva (sama vaaka-asteikko kuin kaistat)
                    if let response, response.count == Self.plot.count {
                        var rp = Path()
                        for (k, f) in Self.plot.enumerated() {
                            let fx = f <= EQ.freqs[0] ? xBand(0) : (f >= EQ.freqs.last! ? xBand(EQ.bands - 1) : bandX(f, xBand))
                            let pt = CGPoint(x: fx, y: yOf(response[k]))
                            if k == 0 { rp.move(to: pt) } else { rp.addLine(to: pt) }
                        }
                        ctx.stroke(rp, with: .color(.white.opacity(0.85)), lineWidth: 1.4)
                    }
                    // pisteet
                    for i in 0..<EQ.bands {
                        let r: CGFloat = dragBand == i ? 9 : 6
                        let c = CGPoint(x: xBand(i), y: yOf(gains[i]))
                        ctx.fill(Path(ellipseIn: CGRect(x: c.x - r, y: c.y - r, width: 2 * r, height: 2 * r)), with: .color(.white))
                    }
                }
                // taajuusmerkinnät
                ForEach(0..<EQ.bands, id: \.self) { i in
                    Text(EQ.shortLabel(EQ.freqs[i]))
                        .font(.system(size: 9.5))
                        .foregroundStyle(Glass.textFaint)
                        .fixedSize()
                        .position(x: xBand(i), y: h - labelH / 2)
                }
                if let b = dragBand {
                    Text(EQ.formatDb(gains[b]))
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(Glass.onAccent)
                        .padding(.horizontal, 8).padding(.vertical, 4)
                        .background(Capsule().fill(theme.accent))
                        .position(x: min(max(xBand(b), 40), w - 40), y: max(yOf(gains[b]) - 26, 14))
                }
            }
            .contentShape(Rectangle())
            .gesture(drag(left: left, right: right, top: top, bottom: bottom), including: editable ? .all : .none)
            .simultaneousGesture(doubleTap(left: left, right: right), including: editable ? .all : .none)
        }
    }

    private func band(at x: CGFloat, left: CGFloat, right: CGFloat) -> Int {
        let i = Int(((x - left) / (right - left) * CGFloat(EQ.bands - 1)).rounded())
        return min(max(i, 0), EQ.bands - 1)
    }

    /// Veto: lähimmän kaistan piste ylös/alas 0,5 dB:n askelin.
    private func drag(left: CGFloat, right: CGFloat, top: CGFloat, bottom: CGFloat) -> some Gesture {
        DragGesture(minimumDistance: 0)
            .onChanged { v in
                if dragBand == nil { dragBand = band(at: v.startLocation.x, left: left, right: right) }
                guard let b = dragBand else { return }
                let t = Double((bottom - v.location.y) / (bottom - top))
                let raw = t * 2 * range - range
                let db = (min(max(raw, -EQ.maxGainDb), EQ.maxGainDb) * 2).rounded() / 2
                if gains[b] != db {
                    gains[b] = db
                    onEdit?(gains)
                }
            }
            .onEnded { _ in
                dragBand = nil
                onEditEnd?(gains)
            }
    }

    /// Kaksoisnapautus nollaa kaistan.
    private func doubleTap(left: CGFloat, right: CGFloat) -> some Gesture {
        SpatialTapGesture(count: 2).onEnded { v in
            let b = band(at: v.location.x, left: left, right: right)
            gains[b] = 0
            onEdit?(gains)
            onEditEnd?(gains)
        }
    }

    /// Taajuuden vaakasijainti kaistojen välissä (log-interpolointi kaistojen keskitaajuuksien välillä).
    private func bandX(_ f: Double, _ xBand: (Int) -> CGFloat) -> CGFloat {
        var i = 0
        while i < EQ.bands - 2 && f > EQ.freqs[i + 1] { i += 1 }
        let t = (log(f) - log(EQ.freqs[i])) / (log(EQ.freqs[i + 1]) - log(EQ.freqs[i]))
        return xBand(i) + (xBand(i + 1) - xBand(i)) * CGFloat(min(max(t, 0), 1))
    }
}

/// Pieni esikatselukäyrä (profiilit, kuulotestin ja mittauksen tulokset).
public struct MiniCurve: View {
    let gains: [Double]
    let theme: ColorTheme
    var range: Double
    public init(_ gains: [Double], theme: ColorTheme, range: Double = 12) { self.gains = gains; self.theme = theme; self.range = range }
    public var body: some View {
        Canvas { ctx, size in
            let w = size.width, h = size.height
            let y: (Double) -> CGFloat = { h / 2 - CGFloat(min(max($0, -range), range) / range) * (h / 2 - 4) }
            var zero = Path(); zero.move(to: CGPoint(x: 0, y: h / 2)); zero.addLine(to: CGPoint(x: w, y: h / 2))
            ctx.stroke(zero, with: .color(.white.opacity(0.18)), style: StrokeStyle(lineWidth: 1, dash: [3, 3]))
            var p = Path()
            for i in 0..<gains.count {
                let pt = CGPoint(x: w * CGFloat(i) / CGFloat(max(gains.count - 1, 1)), y: y(gains[i]))
                if i == 0 { p.move(to: pt) } else {
                    let prev = CGPoint(x: w * CGFloat(i - 1) / CGFloat(gains.count - 1), y: y(gains[i - 1]))
                    let mx = (prev.x + pt.x) / 2
                    p.addCurve(to: pt, control1: CGPoint(x: mx, y: prev.y), control2: CGPoint(x: mx, y: pt.y))
                }
            }
            ctx.stroke(p, with: .linearGradient(Gradient(colors: [theme.accent, theme.accent2, theme.curveEnd]),
                                                startPoint: .zero, endPoint: CGPoint(x: w, y: 0)),
                       style: StrokeStyle(lineWidth: 3, lineCap: .round, lineJoin: .round))
        }
    }
}
