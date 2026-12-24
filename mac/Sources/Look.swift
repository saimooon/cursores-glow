import Foundation
import CoreGraphics

/// Same styles, colors and names as the Windows program (src/Look.cs).
enum Style: String, CaseIterable {
    case claro, oscuro, gamer
    var label: String { rawValue.prefix(1).uppercased() + rawValue.dropFirst() }
}

struct RGB: Equatable {
    var r: CGFloat, g: CGFloat, b: CGFloat // 0...255
    init(_ r: CGFloat, _ g: CGFloat, _ b: CGFloat) { self.r = r; self.g = g; self.b = b }
    init(hex: Int) { self.init(CGFloat(hex >> 16 & 255), CGFloat(hex >> 8 & 255), CGFloat(hex & 255)) }

    static let white = RGB(255, 255, 255)

    func mixed(_ o: RGB, _ t: CGFloat) -> RGB { RGB(r + (o.r - r) * t, g + (o.g - g) * t, b + (o.b - b) * t) }
    func cg(_ alpha: CGFloat = 1) -> CGColor { CGColor(srgbRed: r / 255, green: g / 255, blue: b / 255, alpha: alpha) }

    static func hue(_ turn: CGFloat) -> RGB {
        let h = (turn - floor(turn)) * 6, x = 1 - abs(h.truncatingRemainder(dividingBy: 2) - 1)
        let c: (CGFloat, CGFloat, CGFloat)
        switch Int(h) % 6 {
        case 0: c = (1, x, 0)
        case 1: c = (x, 1, 0)
        case 2: c = (0, 1, x)
        case 3: c = (0, x, 1)
        case 4: c = (x, 0, 1)
        default: c = (1, 0, x)
        }
        return RGB(40 + 215 * c.0, 40 + 215 * c.1, 40 + 215 * c.2)
    }
}

enum Ink: Equatable {
    case solid(Int)
    case rgb1 // every color, drawn around the edge by a moving light in gamer
    case rgb2 // a few neighboring colors at a time
}

struct Look: Equatable {
    var style: Style
    var ink: Ink

    static let swatches: [(name: String, hex: Int)] = [
        ("Rojo", 0xFF2D3F), ("Naranja", 0xFF7A1A), ("Ámbar", 0xFFB300), ("Amarillo", 0xFFE600), ("Lima", 0xA6F500),
        ("Verde", 0x12D65B), ("Turquesa", 0x00D9B2), ("Cian", 0x00D4FF), ("Azul", 0x1A84FF), ("Índigo", 0x5B5BFF),
        ("Violeta", 0x9B4DFF), ("Magenta", 0xF02BE0), ("Rosa", 0xFF5C9E), ("Blanco", 0xFFFFFF), ("Negro", 0x15171C)
    ]

    var many: Bool { if case .solid = ink { return false } else { return true } }
    var traced: Bool { ink == .rgb1 && style == .gamer }
    private var slow: Bool { traced || ink == .rgb2 }

    /// The window server takes 24 frames at most; one turn lasts the same as on Windows.
    var frames: Int { slow ? 24 : 18 }
    var turn: Double { slow ? 2.4 : 0.9 }

    func moves(_ role: String) -> Bool { many || role == "Wait" || role == "AppStarting" }

    var luminance: CGFloat {
        guard case .solid(let hex) = ink else { return 0.5 }
        let c = RGB(hex: hex)
        return (0.299 * c.r + 0.587 * c.g + 0.114 * c.b) / 255
    }

    var colorName: String {
        switch ink {
        case .rgb1: return "RGB 1"
        case .rgb2: return "RGB 2"
        case .solid(let hex): return Look.swatches.first { $0.hex == hex }?.name ?? String(format: "#%06X", hex)
        }
    }

    /// Color as saved and as written in the terminal.
    var code: String {
        switch ink {
        case .rgb1: return "rgb1"
        case .rgb2: return "rgb2"
        case .solid(let hex): return String(format: "%06X", hex)
        }
    }

    static func parse(_ style: String, _ color: String) -> Look? {
        guard let s = Style(rawValue: plain(style)) else { return nil }
        let c = plain(color)
        if c == "rgb1" || c == "arcoiris" { return Look(style: s, ink: .rgb1) }
        if c == "rgb2" { return Look(style: s, ink: .rgb2) }
        if let w = swatches.first(where: { plain($0.name) == c }) { return Look(style: s, ink: .solid(w.hex)) }
        guard c.count == 6, let hex = Int(c, radix: 16) else { return nil }
        return Look(style: s, ink: .solid(hex))
    }

    private static func plain(_ t: String) -> String {
        t.folding(options: [.diacriticInsensitive, .caseInsensitive], locale: Locale(identifier: "es"))
            .lowercased().filter { $0.isASCII && ($0.isLetter || $0.isNumber) }
    }
}

enum PointerSize {
    static let base: CGFloat = 32
    static let all: [CGFloat] = [1, 1.25, 1.75, 2, 2.5, 3]
    static func label(_ s: CGFloat) -> String { "×" + String(format: "%g", Double(s)).replacingOccurrences(of: ".", with: ",") }
    static func parse(_ t: String) -> CGFloat? {
        guard let v = Double(t.replacingOccurrences(of: ",", with: ".")) else { return nil }
        return all.first { $0 == CGFloat(v) }
    }
}
