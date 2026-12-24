import Foundation

// No arguments: the window. The same options as on Windows: --instalar ESTILO COLOR [TAMAÑO], --restaurar and
// --desinstalar (0 done, 1 error, 2 wrong arguments, 3 nothing to restore). --agente is what starts with the session.
let args = Array(CommandLine.arguments.dropFirst()).filter { !$0.hasPrefix("-psn") }

switch (args.first, args.count) {
case (nil, _):
    App.run()
case ("--agente", 1):
    Installer.runAgent()
case ("--instalar", 3), ("--instalar", 4):
    guard let look = Look.parse(args[1], args[2]), let scale = PointerSize.parse(args.count == 4 ? args[3] : "1") else { exit(2) }
    do { try Installer.install(look, scale) } catch { FileHandle.standardError.write("\(error)\n".data(using: .utf8)!); exit(1) }
case ("--restaurar", 1):
    if Installer.saved == nil { exit(3) }
    Installer.uninstall()
case ("--desinstalar", 1):
    Installer.uninstall()
default:
    exit(2)
}
