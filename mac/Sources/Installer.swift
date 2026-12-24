import AppKit

/// Remembers the choice and keeps it on: macOS forgets the cursors on logging out and sometimes on changing screens,
/// so a helper puts them back. It is a copy of this program inside it with its own identity: with the same one, macOS
/// would take the app as already open and never show the window.
enum Installer {
    private static let label = "cl.simonandaur.cursoresglow"
    private static var plist: URL {
        FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/LaunchAgents/\(label).plist")
    }
    private static let store = Bundle.main.bundleIdentifier == label ? UserDefaults.standard : UserDefaults(suiteName: label)!
    private static var domain: String { "gui/\(getuid())" }

    static var saved: (look: Look, scale: CGFloat)? {
        let d = store
        guard let s = d.string(forKey: "estilo"), let c = d.string(forKey: "color"), let look = Look.parse(s, c) else { return nil }
        return (look, PointerSize.parse(d.string(forKey: "tamano") ?? "1") ?? 1)
    }

    /// Opened from the disk image or from Downloads, macOS may run a temporary copy: the agent could not find it later.
    static var settled: Bool {
        let path = Bundle.main.bundlePath
        return path.hasPrefix("/Applications/") || path.hasPrefix(NSHomeDirectory() + "/Applications/")
    }

    static func install(_ look: Look, _ scale: CGFloat) throws {
        try CursorServer.apply(look, scale)
        let d = store
        d.set(look.style.rawValue, forKey: "estilo")
        d.set(look.code, forKey: "color")
        d.set(String(format: "%g", Double(scale)), forKey: "tamano")
        d.synchronize()
        if settled { try startAgent() }
    }

    static func uninstall() {
        launchctl("bootout", "\(domain)/\(label)")
        try? FileManager.default.removeItem(at: plist)
        for key in ["estilo", "color", "tamano"] { store.removeObject(forKey: key) }
        store.synchronize()
        CursorServer.restore()
    }

    private static func startAgent() throws {
        let helper = Bundle.main.bundlePath + "/Contents/Helpers/Ayudante.app/Contents/MacOS/CursoresGlow"
        let content: [String: Any] = ["Label": label, "ProgramArguments": [helper, "--agente"], "RunAtLoad": true, "LimitLoadToSessionType": "Aqua"]
        let data = try PropertyListSerialization.data(fromPropertyList: content, format: .xml, options: 0)
        let same = (try? Data(contentsOf: plist)) == data
        if same && launchctl("kickstart", "-k", "\(domain)/\(label)") == 0 { return }
        try FileManager.default.createDirectory(at: plist.deletingLastPathComponent(), withIntermediateDirectories: true)
        try data.write(to: plist, options: .atomic)
        launchctl("bootout", "\(domain)/\(label)")
        for _ in 0..<10 { // the previous one may take a moment to go
            if launchctl("bootstrap", domain, plist.path) == 0 { return }
            usleep(200_000)
        }
        throw Failure(description: "Los cursores ya están puestos, pero no quedarán al reiniciar: macOS no aceptó el inicio automático.")
    }

    @discardableResult private static func launchctl(_ args: String...) -> Int32 {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/launchctl")
        p.arguments = args
        p.standardOutput = FileHandle.nullDevice
        p.standardError = FileHandle.nullDevice
        do { try p.run() } catch { return -1 }
        p.waitUntilExit()
        return p.terminationStatus
    }

    // MARK: agent

    private static var pending: DispatchWorkItem?

    static func runAgent() -> Never {
        guard saved != nil else { exit(0) }
        let app = NSApplication.shared
        app.setActivationPolicy(.prohibited)
        reapply(after: 0)
        CGDisplayRegisterReconfigurationCallback({ _, flags, _ in
            if !flags.contains(.beginConfigurationFlag) { Installer.reapply(after: 1) }
        }, nil)
        for name in [NSWorkspace.didWakeNotification, NSWorkspace.sessionDidBecomeActiveNotification] {
            NSWorkspace.shared.notificationCenter.addObserver(forName: name, object: nil, queue: .main) { _ in reapply(after: 1) }
        }
        app.run()
        exit(0)
    }

    /// Several notices arrive together: it is done once, after the last.
    private static func reapply(after seconds: Double) {
        pending?.cancel()
        let work = DispatchWorkItem {
            store.synchronize()
            if let s = saved { try? CursorServer.apply(s.look, s.scale) }
        }
        pending = work
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds, execute: work)
    }
}
