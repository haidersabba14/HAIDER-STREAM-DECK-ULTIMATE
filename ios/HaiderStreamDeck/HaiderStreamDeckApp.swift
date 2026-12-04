import SwiftUI

@main
struct HaiderStreamDeckApp: App {
    var body: some Scene { WindowGroup { DashboardView() .preferredColorScheme(.dark) } }
}

struct DeckAction: Identifiable, Codable {
    var id = UUID()
    var title: String
    var symbol: String
    var command: String
}

@MainActor final class DeckConnection: ObservableObject {
    @Published var status = "Not connected"
    @Published var address = "192.168.1.10"
    @Published var port = "8765"
    @Published var pairingCode = ""
    private var socket: URLSessionWebSocketTask?

    func connect() {
        guard let url = URL(string: "ws://\\(address):\\(port)/ws") else { status = "Invalid address"; return }
        socket = URLSession.shared.webSocketTask(with: url)
        socket?.resume()
        status = "Connected to companion, awaiting pairing"
        send(["type": "pair", "code": pairingCode])
        receive()
    }
    func sendAction(_ action: String) { send(["action": action]) }
    private func send(_ object: [String: String]) {
        guard let data = try? JSONSerialization.data(withJSONObject: object), let text = String(data: data, encoding: .utf8) else { return }
        socket?.send(.string(text)) { [weak self] error in if let error { Task { @MainActor in self?.status = error.localizedDescription } } }
    }
    private func receive() {
        socket?.receive { [weak self] result in
            guard let self else { return }
            if case .success(.string(let text)) = result, let data = text.data(using: .utf8), let object = try? JSONSerialization.jsonObject(with: data) as? [String: String] {
                Task { @MainActor in self.status = object["type"] == "paired" ? "Paired securely with PC" : (object["message"] ?? object["type"] ?? "Connected") }
            }
            self.receive()
        }
    }
}

struct DashboardView: View {
    @StateObject private var connection = DeckConnection()
    private let actions: [DeckAction] = [
        .init(title: "Volume +", symbol: "speaker.plus.fill", command: "volume-up"),
        .init(title: "Volume -", symbol: "speaker.minus.fill", command: "volume-down"),
        .init(title: "Mute", symbol: "speaker.slash.fill", command: "volume-mute"),
        .init(title: "Lock PC", symbol: "lock.fill", command: "lock-pc"),
        .init(title: "Notepad", symbol: "doc.text.fill", command: "open-notepad")
    ]
    private let columns = [GridItem(.flexible()), GridItem(.flexible()), GridItem(.flexible())]
    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 22) {
                    VStack(alignment: .leading, spacing: 5) {
                        Text("HAIDER").font(.system(size: 13, weight: .bold, design: .rounded)).tracking(5).foregroundStyle(.orange)
                        Text("STREAM DECK").font(.system(size: 30, weight: .black, design: .rounded))
                        Text("ULTIMATE CONTROL CENTER").font(.caption2).tracking(2).foregroundStyle(.secondary)
                    }
                    GroupBox("PC CONNECTION") {
                        VStack(spacing: 10) {
                            TextField("PC IP address", text: $connection.address).textInputAutocapitalization(.never).autocorrectionDisabled()
                            TextField("Port", text: $connection.port).keyboardType(.numberPad)
                            SecureField("6-digit pairing code", text: $connection.pairingCode).keyboardType(.numberPad)
                            Button("CONNECT TO PC") { connection.connect() }.buttonStyle(.borderedProminent).tint(.orange).frame(maxWidth: .infinity)
                            Text(connection.status).font(.caption).foregroundStyle(.secondary)
                        }.padding(.vertical, 5)
                    }
                    Text("CONTROL DECK").font(.headline).tracking(2)
                    LazyVGrid(columns: columns, spacing: 12) {
                        ForEach(actions) { action in
                            Button { connection.sendAction(action.command) } label: {
                                VStack(spacing: 12) {
                                    Image(systemName: action.symbol).font(.system(size: 25, weight: .semibold)).foregroundStyle(.orange)
                                    Text(action.title).font(.caption.weight(.semibold)).foregroundStyle(.white)
                                }.frame(maxWidth: .infinity).frame(height: 112).background(Color.white.opacity(0.06), in: RoundedRectangle(cornerRadius: 20)).overlay(RoundedRectangle(cornerRadius: 20).stroke(Color.orange.opacity(0.35), lineWidth: 1))
                            }
                        }
                    }
                    Text("More modules: OBS, macros, AI, plugins and custom profiles are planned for subsequent builds.").font(.footnote).foregroundStyle(.secondary)
                }.padding()
            }.background(Color(red: 0.035, green: 0.035, blue: 0.045)).toolbar(.hidden)
        }
    }
}
