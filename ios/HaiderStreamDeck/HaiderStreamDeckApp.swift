import SwiftUI
import Combine

@main
struct HaiderStreamDeckApp: App {
    var body: some Scene {
        WindowGroup { DashboardView().preferredColorScheme(.dark) }
    }
}

struct DeckAction: Identifiable, Hashable {
    let id: String
    let title: String
    let symbol: String
    let command: String
    let detail: String
}

@MainActor final class DeckConnection: ObservableObject {
    @Published var status = "غير متصل"
    @Published var address = UserDefaults.standard.string(forKey: "pcAddress") ?? "192.168.1.10"
    @Published var port = UserDefaults.standard.string(forKey: "pcPort") ?? "8765"
    @Published var pairingCode = ""
    @Published var isPaired = false
    private var socket: URLSessionWebSocketTask?

    func connect() {
        guard let portNumber = Int(port), (1...65535).contains(portNumber),
              let url = URL(string: "ws://\(address):\(portNumber)/ws") else {
            status = "تحقق من عنوان IP والمنفذ"; return
        }
        UserDefaults.standard.set(address, forKey: "pcAddress")
        UserDefaults.standard.set(port, forKey: "pcPort")
        socket?.cancel(with: .goingAway, reason: nil)
        isPaired = false
        status = "جارٍ الاتصال..."
        let task = URLSession.shared.webSocketTask(with: url)
        socket = task
        task.resume()
        send(type: "pair", value: pairingCode)
        receiveLoop(task)
    }

    func disconnect() {
        socket?.cancel(with: .goingAway, reason: nil)
        socket = nil
        isPaired = false
        status = "غير متصل"
    }

    func sendAction(_ action: String) {
        guard isPaired else { status = "اتصل بالكمبيوتر أولاً"; return }
        send(type: "action", value: action)
    }

    private func send(type: String, value: String) {
        guard let socket,
              let data = try? JSONSerialization.data(withJSONObject: [type == "pair" ? "type" : "action": type == "pair" ? "pair" : value, type == "pair" ? "code" : "unused": type == "pair" ? value : ""]),
              let text = String(data: data, encoding: .utf8) else { return }
        if type == "pair" {
            let payload = "{\"type\":\"pair\",\"code\":\"\(value)\"}"
            socket.send(.string(payload)) { [weak self] error in
                if let error { Task { @MainActor in self?.status = error.localizedDescription } }
            }
        } else {
            let payload = "{\"action\":\"\(value)\"}"
            socket.send(.string(payload)) { [weak self] error in
                if let error { Task { @MainActor in self?.status = error.localizedDescription } }
            }
        }
        _ = data
        _ = text
    }

    private func receiveLoop(_ task: URLSessionWebSocketTask) {
        task.receive { [weak self] result in
            guard let self else { return }
            switch result {
            case .success(.string(let message)):
                if let data = message.data(using: .utf8),
                   let object = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
                    Task { @MainActor in
                        let type = object["type"] as? String ?? ""
                        if type == "paired" { self.isPaired = true; self.status = "متصل: \(object["device"] as? String ?? "PC")" }
                        else if type == "error" { self.status = object["message"] as? String ?? "خطأ في الاتصال" }
                        else if type == "ok" { self.status = "تم تنفيذ الأمر" }
                    }
                }
            case .failure(let error):
                Task { @MainActor in self.status = "انقطع الاتصال: \(error.localizedDescription)"; self.isPaired = false }
                return
            default: break
            }
            self.receiveLoop(task)
        }
    }
}

struct DeckCatalog {
    static let all: [DeckAction] = [
        .init(id:"volume-up",title:"رفع الصوت",symbol:"speaker.plus.fill",command:"volume-up",detail:"رفع مستوى الصوت"),
        .init(id:"volume-down",title:"خفض الصوت",symbol:"speaker.minus.fill",command:"volume-down",detail:"خفض مستوى الصوت"),
        .init(id:"volume-mute",title:"كتم الصوت",symbol:"speaker.slash.fill",command:"volume-mute",detail:"كتم أو إلغاء الكتم"),
        .init(id:"media-play-pause",title:"تشغيل / إيقاف",symbol:"playpause.fill",command:"media-play-pause",detail:"الوسائط الحالية"),
        .init(id:"media-next",title:"التالي",symbol:"forward.end.fill",command:"media-next",detail:"المقطع التالي"),
        .init(id:"media-previous",title:"السابق",symbol:"backward.end.fill",command:"media-previous",detail:"المقطع السابق"),
        .init(id:"lock-pc",title:"قفل الكمبيوتر",symbol:"lock.fill",command:"lock-pc",detail:"قفل جلسة Windows"),
        .init(id:"open-notepad",title:"المفكرة",symbol:"doc.text.fill",command:"open-notepad",detail:"فتح Notepad"),
        .init(id:"open-calculator",title:"الحاسبة",symbol:"calculator",command:"open-calculator",detail:"فتح Calculator"),
        .init(id:"open-explorer",title:"الملفات",symbol:"folder.fill",command:"open-explorer",detail:"فتح مستكشف الملفات"),
        .init(id:"open-browser",title:"المتصفح",symbol:"globe",command:"open-browser",detail:"فتح المتصفح الافتراضي"),
        .init(id:"open-task-manager",title:"مدير المهام",symbol:"chart.bar.xaxis",command:"open-task-manager",detail:"فتح Task Manager"),
        .init(id:"screenshot",title:"لقطة شاشة",symbol:"camera.fill",command:"screenshot",detail:"إرسال أمر Print Screen"),
        .init(id:"show-desktop",title:"سطح المكتب",symbol:"desktopcomputer",command:"show-desktop",detail:"إظهار سطح المكتب"),
        .init(id:"open-settings",title:"إعدادات Windows",symbol:"gearshape.fill",command:"open-settings",detail:"فتح إعدادات النظام"),
        .init(id:"open-obs",title:"تشغيل OBS",symbol:"record.circle",command:"open-obs",detail:"تشغيل OBS Studio إذا كان مثبتاً"),
        .init(id:"obs-start-recording",title:"بدء التسجيل",symbol:"record.circle.fill",command:"obs-start-recording",detail:"بدء تسجيل OBS"),
        .init(id:"obs-stop-recording",title:"إيقاف التسجيل",symbol:"stop.circle.fill",command:"obs-stop-recording",detail:"إيقاف تسجيل OBS"),
        .init(id:"obs-start-stream",title:"بدء البث",symbol:"dot.radiowaves.left.and.right",command:"obs-start-stream",detail:"بدء بث OBS"),
        .init(id:"obs-stop-stream",title:"إيقاف البث",symbol:"stop.fill",command:"obs-stop-stream",detail:"إيقاف بث OBS"),
        .init(id:"obs-toggle-mic",title:"كتم ميكروفون OBS",symbol:"mic.slash.fill",command:"obs-toggle-mic",detail:"تبديل كتم الميكروفون الافتراضي"),
        .init(id:"obs-next-scene",title:"المشهد التالي",symbol:"rectangle.stack.fill",command:"obs-next-scene",detail:"الانتقال للمشهد التالي"),
        .init(id:"obs-previous-scene",title:"المشهد السابق",symbol:"rectangle.stack",command:"obs-previous-scene",detail:"العودة للمشهد السابق"),
        .init(id:"obs-studio-mode",title:"وضع الاستوديو",symbol:"rectangle.split.2x1.fill",command:"obs-studio-mode",detail:"تبديل وضع الاستوديو")
    ]
    static func action(_ id: String) -> DeckAction { all.first(where: { $0.id == id }) ?? all[0] }
}

struct DashboardView: View {
    @StateObject private var connection = DeckConnection()
    @AppStorage("deckProfile") private var profile = "الأساسي"
    @AppStorage("savedMacros") private var savedMacros = "[]"
    @State private var macroName = ""
    @State private var macroCommands = "volume-up,volume-down,volume-mute"
    @State private var showMacroEditor = false
    @State private var customTitle = ""
    @State private var customCommand = "open-notepad"
    @State private var showCustomEditor = false
    @State private var customButtons: [String] = []
    @State private var search = ""

    private let columns = [GridItem(.flexible()), GridItem(.flexible()), GridItem(.flexible())]
    private var filtered: [DeckAction] {
        DeckCatalog.all.filter { search.isEmpty || $0.title.localizedCaseInsensitiveContains(search) || $0.detail.localizedCaseInsensitiveContains(search) }
    }

    var body: some View {
        TabView {
            home.tabItem { Label("الرئيسية", systemImage:"square.grid.2x2.fill") }
            controls.tabItem { Label("التحكم", systemImage:"slider.horizontal.3") }
            macros.tabItem { Label("ماكرو", systemImage:"bolt.fill") }
            profiles.tabItem { Label("الملفات", systemImage:"square.stack.3d.up.fill") }
            tools.tabItem { Label("الأدوات", systemImage:"wrench.and.screwdriver.fill") }
        }
        .tint(Color(red:0.95,green:0.62,blue:0.22))
        .preferredColorScheme(.dark)
    }

    private var home: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment:.leading,spacing:20) {
                    header
                    connectionCard
                    HStack {
                        Text("لوحة التحكم").font(.title3.bold())
                        Spacer()
                        Menu {
                            Button("الأساسي") { profile = "الأساسي" }
                            Button("الألعاب") { profile = "الألعاب" }
                            Button("البث") { profile = "البث" }
                            Button("الإنتاجية") { profile = "الإنتاجية" }
                        } label: { Label(profile,systemImage:"square.stack.3d.up").font(.caption.bold()).foregroundStyle(.orange) }
                    }
                    LazyVGrid(columns:columns,spacing:12) {
                        ForEach(homeActions) { action in actionTile(action) }
                    }
                    Text("الأوامر تعمل عند اتصال تطبيق Companion على Windows.").font(.caption).foregroundStyle(.secondary)
                }.padding()
            }.background(Color.black).toolbar(.hidden)
        }
    }

    private var homeActions: [DeckAction] {
        switch profile {
        case "الألعاب": return ["volume-up","volume-down","volume-mute","media-play-pause","open-browser","lock-pc"].map(DeckCatalog.action)
        case "البث": return ["open-obs","obs-start-recording","obs-stop-recording","obs-start-stream","obs-stop-stream","obs-toggle-mic"].map(DeckCatalog.action)
        case "الإنتاجية": return ["open-notepad","open-calculator","open-explorer","open-browser","open-task-manager","screenshot"].map(DeckCatalog.action)
        default: return ["volume-up","volume-down","volume-mute","lock-pc","open-notepad","open-obs"].map(DeckCatalog.action)
        }
    }

    private var header: some View {
        VStack(alignment:.leading,spacing:5) {
            Text("HAIDER").font(.system(size:13,weight:.black,design:.rounded)).tracking(7).foregroundStyle(.orange)
            Text("STREAM DECK").font(.system(size:31,weight:.black,design:.rounded))
            Text("ULTIMATE CONTROL CENTER").font(.caption2.weight(.bold)).tracking(2).foregroundStyle(.secondary)
        }.padding(.vertical,8)
    }

    private var connectionCard: some View {
        VStack(alignment:.leading,spacing:12) {
            HStack { Label("اتصال الكمبيوتر",systemImage:"desktopcomputer").font(.headline); Spacer(); Circle().fill(connection.isPaired ? .green : .orange).frame(width:8,height:8) }
            TextField("عنوان IP للكمبيوتر",text:$connection.address).textInputAutocapitalization(.never).autocorrectionDisabled().keyboardType(.decimalPad).padding(11).background(.white.opacity(0.06),in:RoundedRectangle(cornerRadius:10))
            HStack {
                TextField("Port",text:$connection.port).keyboardType(.numberPad).padding(11).background(.white.opacity(0.06),in:RoundedRectangle(cornerRadius:10))
                SecureField("رمز الاقتران",text:$connection.pairingCode).keyboardType(.numberPad).padding(11).background(.white.opacity(0.06),in:RoundedRectangle(cornerRadius:10))
            }
            HStack {
                Button { connection.connect() } label: { Label("اتصال",systemImage:"link").frame(maxWidth:.infinity).padding(11) }.buttonStyle(.borderedProminent).tint(.orange)
                Button { connection.disconnect() } label: { Label("فصل",systemImage:"xmark").frame(maxWidth:.infinity).padding(11) }.buttonStyle(.bordered)
            }
            Text(connection.status).font(.caption).foregroundStyle(connection.isPaired ? .green : .secondary)
        }.padding(16).background(Color(white:0.09),in:RoundedRectangle(cornerRadius:18)).overlay(RoundedRectangle(cornerRadius:18).stroke(.orange.opacity(0.25),lineWidth:1))
    }

    private var controls: some View {
        NavigationStack {
            VStack(spacing:12) {
                TextField("ابحث عن أمر...",text:$search).textFieldStyle(.roundedBorder).padding(.horizontal)
                ScrollView {
                    LazyVGrid(columns:columns,spacing:12) {
                        ForEach(filtered) { action in actionTile(action) }
                    }.padding()
                }
            }.background(Color.black).navigationTitle("كل الأوامر")
        }
    }

    private func actionTile(_ action: DeckAction) -> some View {
        Button { connection.sendAction(action.command) } label: {
            VStack(spacing:10) {
                Image(systemName:action.symbol).font(.system(size:24,weight:.semibold)).foregroundStyle(.orange)
                Text(action.title).font(.caption.bold()).foregroundStyle(.white).multilineTextAlignment(.center)
            }.frame(maxWidth:.infinity).frame(height:105).background(Color(white:0.085),in:RoundedRectangle(cornerRadius:17)).overlay(RoundedRectangle(cornerRadius:17).stroke(.orange.opacity(0.22),lineWidth:1))
        }.buttonStyle(.plain)
    }

    private var macros: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment:.leading,spacing:16) {
                    Text("أنشئ تسلسلاً من الأوامر المسموح بها وشغّله بضغطة واحدة.").font(.subheadline).foregroundStyle(.secondary)
                    Button { showMacroEditor = true } label: { Label("إنشاء ماكرو جديد",systemImage:"plus").frame(maxWidth:.infinity).padding() }.buttonStyle(.borderedProminent).tint(.orange)
                    ForEach(loadMacros(),id:\.name) { macro in
                        Button { runMacro(macro.commands) } label: {
                            HStack { Image(systemName:"bolt.fill").foregroundStyle(.orange); VStack(alignment:.leading) { Text(macro.name).foregroundStyle(.white).bold(); Text("\(macro.commands.count) أوامر").font(.caption).foregroundStyle(.secondary) }; Spacer(); Image(systemName:"play.fill").foregroundStyle(.orange) }
                                .padding().background(Color(white:0.09),in:RoundedRectangle(cornerRadius:14))
                        }
                    }
                }.padding()
            }.background(Color.black).navigationTitle("الماكرو")
            .sheet(isPresented:$showMacroEditor) {
                NavigationStack {
                    Form {
                        TextField("اسم الماكرو",text:$macroName)
                        TextField("الأوامر مفصولة بفاصلة",text:$macroCommands,axis:.vertical)
                        Text("أوامر مسموحة: volume-up, volume-down, volume-mute, lock-pc, open-notepad, open-calculator, open-explorer, open-browser, screenshot, media-play-pause")
                            .font(.caption).foregroundStyle(.secondary)
                    }.navigationTitle("ماكرو جديد").toolbar {
                        ToolbarItem(placement:.cancellationAction) { Button("إلغاء") { showMacroEditor = false } }
                        ToolbarItem(placement:.confirmationAction) { Button("حفظ") { saveMacro(); showMacroEditor = false } }
                    }
                }.presentationDetents([.medium,.large])
            }
        }
    }

    private struct Macro: Codable, Hashable { let name: String; let commands: [String] }
    private func loadMacros() -> [Macro] {
        guard let data = savedMacros.data(using:.utf8), let value = try? JSONDecoder().decode([Macro].self,from:data) else { return [] }
        return value
    }
    private func saveMacro() {
        let allowed = Set(DeckCatalog.all.map(\.command))
        let commands = macroCommands.split(separator:",").map { $0.trimmingCharacters(in:.whitespacesAndNewlines) }.filter { allowed.contains($0) }
        guard !macroName.trimmingCharacters(in:.whitespaces).isEmpty, !commands.isEmpty else { return }
        var items = loadMacros()
        items.append(Macro(name:macroName,commands:commands))
        if let data = try? JSONEncoder().encode(items), let text = String(data:data,encoding:.utf8) { savedMacros = text }
        macroName = ""
    }
    private func runMacro(_ commands: [String]) {
        guard connection.isPaired else { connection.status = "اتصل بالكمبيوتر أولاً"; return }
        Task { @MainActor in
            for command in commands {
                connection.sendAction(command)
                try? await Task.sleep(nanoseconds:450_000_000)
            }
        }
    }

    private var profiles: some View {
        NavigationStack {
            List {
                profileRow("الأساسي","square.grid.2x2.fill","أوامر يومية")
                profileRow("الألعاب","gamecontroller.fill","الصوت والوسائط والتحكم")
                profileRow("البث","dot.radiowaves.left.and.right","تشغيل OBS والوسائط")
                profileRow("الإنتاجية","briefcase.fill","الملفات والتطبيقات")
            }.scrollContentBackground(.hidden).background(Color.black).navigationTitle("Profiles")
        }
    }
    private func profileRow(_ name:String,_ icon:String,_ detail:String) -> some View {
        Button { profile = name } label: {
            HStack { Image(systemName:icon).foregroundStyle(.orange).frame(width:28); VStack(alignment:.leading) { Text(name).foregroundStyle(.white).bold(); Text(detail).font(.caption).foregroundStyle(.secondary) }; Spacer(); if profile == name { Image(systemName:"checkmark.circle.fill").foregroundStyle(.orange) } }
        }.listRowBackground(Color(white:0.08))
    }

    private var tools: some View {
        NavigationStack {
            List {
                Section("أدوات النظام") {
                    toolRow("مدير المهام","chart.bar.xaxis","open-task-manager")
                    toolRow("لقطة شاشة","camera","screenshot")
                    toolRow("إعدادات Windows","gearshape","open-settings")
                    toolRow("إظهار سطح المكتب","desktopcomputer","show-desktop")
                }
                Section("البث والتكامل") {
                    toolRow("تشغيل OBS Studio","record.circle","open-obs")\n                    toolRow("بدء التسجيل","record.circle.fill","obs-start-recording")\n                    toolRow("إيقاف التسجيل","stop.circle.fill","obs-stop-recording")\n                    toolRow("بدء البث","dot.radiowaves.left.and.right","obs-start-stream")\n                    toolRow("إيقاف البث","stop.fill","obs-stop-stream")\n                    toolRow("كتم ميكروفون OBS","mic.slash.fill","obs-toggle-mic")\n                    toolRow("المشهد التالي","rectangle.stack.fill","obs-next-scene")\n                    toolRow("المشهد السابق","rectangle.stack","obs-previous-scene")\n                    toolRow("وضع الاستوديو","rectangle.split.2x1.fill","obs-studio-mode")
                    Text("تحكم OBS يتطلب تشغيل OBS Studio وتفعيل WebSocket Server من Tools → WebSocket Server Settings. المنفذ الافتراضي 4455. عيّن كلمة المرور في متغير البيئة HAIDER_OBS_PASSWORD على الكمبيوتر قبل تشغيل Companion.")
                        .font(.caption).foregroundStyle(.secondary)
                }
                Section("الذكاء الاصطناعي") {
                    Label("واجهة الذكاء الاصطناعي جاهزة للتكامل",systemImage:"sparkles").foregroundStyle(.orange)
                    Text("ربط ChatGPT أو Gemini يحتاج مفتاح API خاصاً بك أو وسيطاً آمناً. لا تضع مفاتيحك السرية داخل التطبيق أو مستودع GitHub.")
                        .font(.caption).foregroundStyle(.secondary)
                }
                Section("الأمان") {
                    Label("أوامر محددة فقط",systemImage:"checkmark.shield.fill").foregroundStyle(.green)
                    Text("لا يوجد تنفيذ أوامر CMD أو PowerShell عشوائية. استخدم الاتصال على شبكة موثوقة فقط؛ اتصال WebSocket الحالي غير مشفّر.")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }.scrollContentBackground(.hidden).background(Color.black).navigationTitle("الأدوات")
        }
    }
    private func toolRow(_ title:String,_ icon:String,_ command:String) -> some View {
        Button { connection.sendAction(command) } label: { Label(title,systemImage:icon).foregroundStyle(.white) }
            .listRowBackground(Color(white:0.08))
    }
}
