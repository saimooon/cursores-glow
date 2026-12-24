import Foundation
import CoreGraphics

struct Failure: Error, CustomStringConvertible { let description: String }

/// macOS has no public way to change the cursors of the whole system. These are the functions it uses itself, known
/// thanks to Mousecape (Alex Zielenski) and Alacatia Labs. They are looked up at run time: where one is missing the
/// program says so instead of crashing. Nothing is written to the system: logging out always brings Apple's back.
enum CursorServer {
    struct Cursor { var images: [CGImage], size: CGSize, hot: CGPoint, frames: Int, frameTime: CGFloat }

    private typealias Connection = @convention(c) () -> Int32
    private typealias Register = @convention(c) (Int32, UnsafePointer<CChar>, Bool, Bool, CGSize, CGPoint, UInt, CGFloat, CFArray, UnsafeMutablePointer<Int32>) -> Int32
    private typealias Copy = @convention(c) (Int32, UnsafePointer<CChar>, UnsafeMutablePointer<CGSize>, UnsafeMutablePointer<CGPoint>, UnsafeMutablePointer<UInt>,
                                             UnsafeMutablePointer<CGFloat>, UnsafeMutablePointer<Unmanaged<CFArray>?>) -> Int32
    private typealias CopyCore = @convention(c) (Int32, Int32, UnsafeMutablePointer<Unmanaged<CFArray>?>, UnsafeMutablePointer<CGSize>, UnsafeMutablePointer<CGPoint>,
                                                 UnsafeMutablePointer<UInt>, UnsafeMutablePointer<CGFloat>) -> Int32
    private typealias DataSize = @convention(c) (Int32, UnsafePointer<CChar>, UnsafeMutablePointer<Int>) -> Int32
    private typealias Remove = @convention(c) (Int32, UnsafePointer<CChar>, Bool) -> Int32
    private typealias Unregister = @convention(c) (Int32) -> Int32
    private typealias GetScale = @convention(c) (Int32, UnsafeMutablePointer<Float>) -> Int32
    private typealias SetScale = @convention(c) (Int32, Float) -> Int32
    private typealias SetCore = @convention(c) (Int32, Int32) -> Int32

    private static func find<T>(_ name: String, _ type: T.Type) -> T? {
        let anyLibrary = UnsafeMutableRawPointer(bitPattern: -2) // RTLD_DEFAULT
        return dlsym(anyLibrary, name).map { unsafeBitCast($0, to: type) }
    }

    private static let connection = find("CGSMainConnectionID", Connection.self)
    private static let registerImages = find("CGSRegisterCursorWithImages", Register.self)
    private static let copyImages = find("CGSCopyRegisteredCursorImages", Copy.self)
    private static let copyCore = find("CoreCursorCopyImages", CopyCore.self)
    private static let dataSize = find("CGSGetRegisteredCursorDataSize", DataSize.self)
    private static let removeCursor = find("CGSRemoveRegisteredCursor", Remove.self)
    private static let unregisterCore = find("CoreCursorUnregisterAll", Unregister.self)
    private static let setCore = find("CoreCursorSet", SetCore.self)

    private static let getScale = find("CGSGetCursorScale", GetScale.self)
    private static let setScale = find("CGSSetCursorScale", SetScale.self)

    static var supported: Bool {
        connection != nil && registerImages != nil && copyImages != nil && dataSize != nil && removeCursor != nil && unregisterCore != nil && setCore != nil
    }
    private static var cid: Int32 { connection!() }

    /// The names under which macOS keeps each cursor. Since macOS 26 the arrow and the text one are drawn from the
    /// names ending in S. The ones that tell what a drag will do (copy, link) stay as Apple's: they carry a meaning.
    private static let main = "com.apple.coregraphics.", core = "com.apple.cursor."
    static let names: [(name: String, role: String)] = [
        ("Arrow", "Arrow"), ("ArrowS", "Arrow"), ("ArrowCtx", "Arrow"), ("IBeam", "IBeam"), ("IBeamS", "IBeam"), ("IBeamXOR", "IBeam"), ("Wait", "Wait")
    ].map { (main + $0.0, $0.1) } + [
        (3, "No"), (4, "AppStarting"), (7, "Crosshair"), (8, "Crosshair"), (11, "SizeAll"), (12, "SizeAll"), (13, "Hand"),
        (17, "SizeWE"), (18, "SizeWE"), (19, "SizeWE"), (20, "Crosshair"), (21, "SizeNS"), (22, "SizeNS"), (23, "SizeNS"), (24, "Arrow"),
        (27, "SizeWE"), (28, "SizeWE"), (29, "SizeNESW"), (30, "SizeNESW"), (31, "SizeNS"), (32, "SizeNS"), (33, "SizeNWSE"),
        (34, "SizeNWSE"), (35, "SizeNWSE"), (36, "SizeNS"), (37, "SizeNESW"), (38, "SizeWE"), (39, "SizeAll"), (40, "Help"), (41, "Crosshair")
    ].map { (core + String($0.0), $0.1) }

    static func exists(_ name: String) -> Bool {
        var size = 0
        return dataSize!(cid, name, &size) == 0 && size > 0
    }

    static func read(_ name: String) -> Cursor? {
        var size = CGSize.zero, hot = CGPoint.zero, frames: UInt = 0, time: CGFloat = 0, list: Unmanaged<CFArray>?
        var status = copyImages!(cid, name, &size, &hot, &frames, &time, &list)
        if status != 0 || list == nil, name.hasPrefix(core), let copyCore = copyCore, let id = Int32(name.dropFirst(core.count)) {
            status = copyCore(cid, id, &list, &size, &hot, &frames, &time)
        }
        guard status == 0, let images = list?.takeRetainedValue() as? [CGImage], !images.isEmpty else { return nil }
        return Cursor(images: images, size: size, hot: hot, frames: Int(frames), frameTime: time)
    }

    private static func write(_ name: String, _ raw: Cursor) -> Bool {
        let c = thinned(raw)
        var seed: Int32 = 0
        return registerImages!(cid, name, true, true, c.size, c.hot, UInt(c.frames), c.frameTime, c.images as CFArray, &seed) == 0
    }

    /// The server refuses more than 24 frames, and Apple's own wait cursor can have more: keep one of every few.
    private static func thinned(_ c: Cursor) -> Cursor {
        guard c.frames > 24 else { return c }
        let step = (c.frames + 23) / 24, kept = (c.frames + step - 1) / step
        var out = c
        out.images = c.images.compactMap { image in
            let w = image.width, h = image.height / c.frames
            guard let g = CGContext(data: nil, width: w, height: h * kept, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                    bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else { return nil }
            for i in 0..<kept {
                guard let frame = image.cropping(to: CGRect(x: 0, y: i * step * h, width: w, height: h)) else { return nil }
                g.draw(frame, in: CGRect(x: 0, y: (kept - 1 - i) * h, width: w, height: h))
            }
            return g.makeImage()
        }
        out.frames = kept
        out.frameTime = c.frameTime * CGFloat(step)
        return out
    }

    // MARK: apply and go back

    /// Registering leaves the last one on the screen, so the arrow goes back. And the pointer stays as it was until
    /// something redraws it: its size is touched and left the same.
    private static func redraw() {
        _ = setCore!(cid, 0)
        var scale: Float = 0
        guard let getScale = getScale, let setScale = setScale, getScale(cid, &scale) == 0, scale > 0 else { return }
        _ = setScale(cid, scale + 0.3)
        _ = setScale(cid, scale)
    }

    private static func backup(_ name: String) -> String { "cl.simonandaur.cursoresglow." + name }

    static func build(_ role: String, _ look: Look, _ scale: CGFloat) -> Cursor {
        let side = PointerSize.base * scale, hot = Shape.of(role, look.style).hot
        let strips = [1, 2].map { Renderer.strip(role, look, pixels: Int(side) * $0) } // normal and Retina screens
        return Cursor(images: strips.map { $0.image }, size: CGSize(width: side, height: side), hot: CGPoint(x: hot.x * scale, y: hot.y * scale),
                      frames: strips[0].frames, frameTime: strips[0].frames > 1 ? CGFloat(look.turn) / CGFloat(strips[0].frames) : 1)
    }

    static func apply(_ look: Look, _ scale: CGFloat) throws {
        guard supported else { throw Failure(description: "Esta versión de macOS no permite cambiar los cursores.") }
        let roles = Array(Set(names.map { $0.role })), lock = NSLock()
        var built = [String: Cursor]()
        DispatchQueue.concurrentPerform(iterations: roles.count) { i in
            let c = build(roles[i], look, scale)
            lock.lock(); built[roles[i]] = c; lock.unlock()
        }
        for (name, role) in names {
            if name.hasPrefix(main) {
                // The ones this macOS does not have are left out; the rest are kept before being changed.
                guard exists(name) else { continue }
                if !exists(backup(name)) {
                    guard let original = read(name), write(backup(name), original) else { restore(); throw Failure(description: "No se pudo guardar el cursor original (\(name)).") }
                }
            }
            guard write(name, built[role]!) else { restore(); throw Failure(description: "macOS rechazó un cursor (\(name)). Se dejaron los originales.") }
        }
        redraw()
    }

    static func restore() {
        guard supported else { return }
        for (name, _) in names where name.hasPrefix(main) && exists(backup(name)) {
            if let original = read(backup(name)) { _ = write(name, original) }
            _ = removeCursor!(cid, backup(name), true)
        }
        _ = unregisterCore!(cid) // the rest are loaded again by the system when they are asked for
        for id in 0..<45 { _ = setCore!(cid, Int32(id)) }
        redraw()
    }
}
