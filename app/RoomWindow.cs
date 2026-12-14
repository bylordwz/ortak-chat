using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace OrtakChat {
 internal enum RoomSignal { None, Joined, Left }

 internal sealed class FrameResult {
  public RoomSignal Signal;
  public string Topic = "";
  public string Ref = "";
  public bool IsJoinRequest;
  public bool IsLeaveRequest;
  public bool IsReply;
  public readonly List<object> Rows = new List<object>();
 }

 // Only public room comments and gifts go to the local renderer.
 internal static class RoomMessages {
  static readonly Dictionary<string, string> GiftNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["cay"] = "Çay", ["ayran"] = "Ayran", ["simit"] = "Simit", ["misir"] = "Mısır",
    ["kahve"] = "Kahve", ["dondurma"] = "Dondurma", ["lokum"] = "Lokum", ["kestane"] = "Kestane",
    ["kunefe"] = "Künefe", ["doner"] = "Döner", ["cikolata"] = "Çikolata", ["karpuz"] = "Karpuz",
    ["pasta"] = "Pasta", ["baklava"] = "Baklava", ["kahvalti"] = "Serpme kahvaltı", ["ziyafet"] = "Ziyafet",
    ["dev_solen"] = "Dev şölen", ["kuzu_cevirme"] = "Kuzu çevirme",
    ["yonca"] = "Yonca", ["yildiz"] = "Yıldız", ["kelebek"] = "Kelebek", ["ugur_bocegi"] = "Uğur böceği",
    ["papatya"] = "Papatya", ["aycicegi"] = "Ayçiçeği", ["gul"] = "Gül", ["fidan"] = "Fidan",
    ["lale"] = "Lale", ["gokkusagi"] = "Gökkuşağı", ["balon"] = "Balon", ["konfeti"] = "Konfeti",
    ["buket"] = "Buket", ["ayicik"] = "Ayıcık", ["yuz_gul"] = "100 gül", ["orkide"] = "Orkide",
    ["cicek_yagmuru"] = "Çiçek yağmuru", ["gul_bahcesi"] = "Gül bahçesi", ["havai_fisek"] = "Havai fişek",
    ["bisiklet"] = "Bisiklet", ["skuter"] = "Skuter", ["motosiklet"] = "Motosiklet",
    ["spor_araba"] = "Spor araba", ["yat"] = "Yat", ["jet"] = "Jet", ["sato"] = "Şato", ["ada"] = "Ada"
  };

  static readonly string[] ContainerKeys = {
    "olaylar", "yuk", "payload", "data", "record", "new",
    "message", "events", "event", "messages", "records", "row", "value"
  };

  internal static bool IsChannelTopic(string topic) {
    if (string.IsNullOrEmpty(topic)) return false;
    if (topic.IndexOf("dm-thread", StringComparison.OrdinalIgnoreCase) >= 0 ||
        topic.IndexOf("direct_messages", StringComparison.OrdinalIgnoreCase) >= 0 ||
        topic.IndexOf("kisi:", StringComparison.OrdinalIgnoreCase) >= 0) return false;
    return topic.IndexOf("channelflow:", StringComparison.OrdinalIgnoreCase) >= 0 ||
           topic.IndexOf("channel_events", StringComparison.OrdinalIgnoreCase) >= 0;
  }

  static string GiftLabel(string key) {
    if (string.IsNullOrWhiteSpace(key)) return "İkram";
    return GiftNames.TryGetValue(key.Trim(), out var name) ? name : key.Trim();
  }

  static string Value(Dictionary<string, object> d, string key) {
    if (!d.TryGetValue(key, out var v) || v == null) return "";
    if (v is string s) return s;
    if (v is int || v is long || v is short || v is byte || v is decimal || v is double)
      return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
    return "";
  }

  static string Limit(string s, int n) => s.Length <= n ? s : s.Substring(0, n);

  internal static void Collect(object obj, List<object> output, int depth) {
    if (depth > 12 || obj == null || output.Count >= 50) return;
    if (obj is Dictionary<string, object> d) {
      if (d.ContainsKey("recipient_id") || d.ContainsKey("receiver_id") || d.ContainsKey("sender_id") ||
          d.ContainsKey("private_message") || d.ContainsKey("conversation_id") ||
          (d.ContainsKey("is_private") && Equals(d["is_private"], true))) return;

      var name = Value(d, "display_name");
      var type = Value(d, "type");
      if (type == "") type = Value(d, "kind");
      if (name.Length != 0) {
        string kind = "chat", text = "";
        if (type == "" || type == "message" || type == "chat") {
          text = Value(d, "content");
          if (string.IsNullOrWhiteSpace(text) && Value(d, "medya_id") != "") {
            var mt = Value(d, "medya_tur");
            text = mt.IndexOf("gif", StringComparison.OrdinalIgnoreCase) >= 0 ? "[GIF]" : "[Medya]";
          }
        } else if (type == "mektup") {
          var body = Value(d, "content");
          if (!string.IsNullOrWhiteSpace(body)) text = "✉️ " + body;
        } else if (type == "cheers" || type == "gift" || type == "yumurta_verildi" || type == "pro_gift" || type == "zarf") {
          kind = "gift";
          if (type == "pro_gift") {
            var rawMonths = Value(d, "content");
            text = "🎁 Pro hediyesi" + (int.TryParse(rawMonths, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mo) && mo > 0 ? " (" + mo + " ay)" : "");
          } else if (type == "zarf") {
            text = "🎁 Zarf";
          } else {
            var label = type == "yumurta_verildi" ? "Yumurta" : GiftLabel(Value(d, "gift"));
            var count = Value(d, "adet");
            text = "🎁 " + label + (count != "" && count != "1" ? " ×" + count : "");
          }
        } else {
          return;
        }
        if (string.IsNullOrWhiteSpace(text)) return;
        var avatar = Value(d, "avatar_url");
        if (avatar.Length == 0) avatar = Value(d, "avatar");
        int.TryParse(Value(d, "level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var level);
        var role = Value(d, "role");
        var id = Value(d, "id");
        if (id.Length == 0 && Value(d, "created_at") != "") id = Value(d, "created_at") + name + text;
        output.Add(new { kind, id = Limit(id, 256), text = Limit(text, 500), user = Limit(name, 50), level, avatar = Limit(avatar, 1499), mod = role == "5" || role == "10" });
        return;
      }

      foreach (var key in ContainerKeys) {
        if (d.TryGetValue(key, out var item)) Collect(item, output, depth + 1);
      }
    } else if (obj is IList list) {
      foreach (var item in list) Collect(item, output, depth + 1);
    }
  }

  static void ParseJsonObjects(string text, List<object> output) {
    if (string.IsNullOrEmpty(text) || text.Length > 262144 || text.IndexOf("\"display_name\"", StringComparison.Ordinal) < 0) return;
    var reader = new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = 262144 };
    int first = text.IndexOfAny(new[] { '{', '[' });
    if (first >= 0) {
      try {
        Collect(reader.DeserializeObject(text.Substring(first)), output, 0);
        if (output.Count > 0) return;
      } catch (ArgumentException) { } catch (InvalidOperationException) { }
    }
    int idx = text.IndexOf('{');
    while (idx >= 0 && output.Count < 50) {
      var candidate = ExtractBalancedObject(text, idx);
      if (candidate.Length > 0) {
        if (candidate.IndexOf("\"display_name\"", StringComparison.Ordinal) >= 0) {
          try { Collect(reader.DeserializeObject(candidate), output, 0); }
          catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
        idx = text.IndexOf('{', idx + candidate.Length);
      } else {
        idx = text.IndexOf('{', idx + 1);
      }
    }
  }

  static string ExtractBalancedObject(string s, int start) {
    int depth = 0;
    bool inStr = false, esc = false;
    for (int i = start; i < s.Length; i++) {
      char c = s[i];
      if (inStr) {
        if (esc) esc = false;
        else if (c == '\\') esc = true;
        else if (c == '"') inStr = false;
      } else {
        if (c == '"') inStr = true;
        else if (c == '{') depth++;
        else if (c == '}') {
          depth--;
          if (depth == 0) return s.Substring(start, i - start + 1);
        }
      }
    }
    return "";
  }

  internal static FrameResult ParseFrame(int opcode, string payloadData, bool sent) {
    var result = new FrameResult();
    if (string.IsNullOrEmpty(payloadData) || payloadData.Length > 360000) return result;

    if (opcode == 2) {
      if (sent) return result;
      byte[] bytes;
      try { bytes = Convert.FromBase64String(payloadData); }
      catch (FormatException) { return result; }
      if (bytes.Length == 0 || bytes.Length > 262144) return result;

      // Supabase Realtime v2 binary userBroadcast (kind=4):
      // [kind(1), topicLen(1), eventLen(1), metaLen(1), encoding(1), topic, event, meta, payload]
      if (bytes.Length >= 5 && bytes[0] == 4) {
        int topicLen = bytes[1], eventLen = bytes[2], metaLen = bytes[3], encoding = bytes[4];
        int offset = 5;
        if (offset + topicLen + eventLen + metaLen <= bytes.Length) {
          string topic = Encoding.UTF8.GetString(bytes, offset, topicLen);
          offset += topicLen + eventLen + metaLen;
          if (!IsChannelTopic(topic)) return result;
          result.Topic = topic;
          result.Signal = RoomSignal.Joined;
          if (encoding == 1 && offset < bytes.Length) {
            string json = Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
            ParseJsonObjects(json, result.Rows);
          }
          return result;
        }
      }

      string fallback = Encoding.UTF8.GetString(bytes);
      if (fallback.IndexOf("dm-thread", StringComparison.OrdinalIgnoreCase) >= 0 ||
          fallback.IndexOf("direct_messages", StringComparison.OrdinalIgnoreCase) >= 0 ||
          fallback.IndexOf("kisi:", StringComparison.OrdinalIgnoreCase) >= 0) return result;
      if (fallback.IndexOf("channelflow:", StringComparison.OrdinalIgnoreCase) >= 0) {
        result.Signal = RoomSignal.Joined;
      }
      ParseJsonObjects(fallback, result.Rows);
      return result;
    }

    if (payloadData.Length > 262144) return result;
    if (payloadData.IndexOf("channelflow:", StringComparison.OrdinalIgnoreCase) < 0 &&
        payloadData.IndexOf("channel_events", StringComparison.OrdinalIgnoreCase) < 0 &&
        payloadData.IndexOf("\"display_name\"", StringComparison.Ordinal) < 0) return result;

    object parsed;
    try {
      var reader = new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = 262144 };
      parsed = reader.DeserializeObject(payloadData);
    } catch (ArgumentException) { return result; }
      catch (InvalidOperationException) { return result; }

    if (parsed is object[] arr && arr.Length >= 5) {
      string refId = arr[1] != null ? Convert.ToString(arr[1], CultureInfo.InvariantCulture) : "";
      string topic = arr[2] as string ?? "";
      string evt = arr[3] as string ?? "";
      object payload = arr[4];
      if (!IsChannelTopic(topic)) return result;
      result.Topic = topic;
      result.Ref = refId ?? "";

      if (sent) {
        if (evt == "phx_join") result.IsJoinRequest = true;
        else if (evt == "phx_leave") { result.IsLeaveRequest = true; result.Signal = RoomSignal.Left; }
        return result;
      }

      if (evt == "phx_reply") {
        result.IsReply = true;
        if (payload is Dictionary<string, object> pd) {
          var status = Value(pd, "status");
          if (status == "ok") result.Signal = RoomSignal.Joined;
          else if (status == "error") result.Signal = RoomSignal.Left;
        }
      } else if (evt == "phx_close" || evt == "phx_error") {
        result.Signal = RoomSignal.Left;
      } else if (evt == "broadcast" || evt == "postgres_changes") {
        result.Signal = RoomSignal.Joined;
        Collect(payload, result.Rows, 0);
      }
      return result;
    }

    if (!sent && parsed is Dictionary<string, object> obj) {
      string topic = Value(obj, "topic");
      string evt = Value(obj, "event");
      result.Ref = Value(obj, "ref");
      if (topic.Length > 0 && !IsChannelTopic(topic)) return result;
      if (IsChannelTopic(topic)) {
        result.Topic = topic;
        if (evt == "phx_reply" && obj.TryGetValue("payload", out var pObj) && pObj is Dictionary<string, object> pd) {
          result.IsReply = true;
          var status = Value(pd, "status");
          if (status == "ok") result.Signal = RoomSignal.Joined;
          else if (status == "error") result.Signal = RoomSignal.Left;
        } else if (evt == "phx_close" || evt == "phx_error") {
          result.Signal = RoomSignal.Left;
        } else {
          result.Signal = RoomSignal.Joined;
          Collect(obj, result.Rows, 0);
        }
      } else {
        Collect(obj, result.Rows, 0);
      }
    }
    return result;
  }

  internal static List<object> Parse(string content) {
    var list = new List<object>();
    ParseJsonObjects(content, list);
    return list;
  }
 }

 public class RoomWindow : Window {
  static readonly string VisibilityKeeperScript =
    "(()=>{" +
    "if(!/(^|\\.)lumni\\.live$/i.test(location.hostname))return;" +
    "try{" +
    "Object.defineProperty(document,'hidden',{get:()=>false,configurable:true});" +
    "Object.defineProperty(document,'visibilityState',{get:()=>'visible',configurable:true});" +
    "document.addEventListener('visibilitychange',e=>{if(e.isTrusted)e.stopImmediatePropagation();},true);" +
    "}catch{}" +
    "})();";

  readonly MainWindow controller;
  readonly WebView2 view = new WebView2();
  readonly Dictionary<string, HashSet<string>> activeChannels = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
  readonly HashSet<string> pendingLeaveRefs = new HashSet<string>(StringComparer.Ordinal);
  CoreWebView2DevToolsProtocolEventReceiver wsRecv, wsSent, wsClosed, httpRecv;
  bool released, hasMessages, hasHistoryLoad;
  string lastSentState = "off";

  public RoomWindow(MainWindow main) {
    controller = main; Width = 940; Height = 690;
    Title = "Lumni  ·  Kendi yayın odanı aç  —  Pencereyi kapatınca sohbet bağlantısı sürer";
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
    Content = view;
    SourceInitialized += (s, e) => { if (!ScreenGuard.Protect(this)) controller.ShowPrivacy(false); };
    Closing += (s, e) => { if (!released) { e.Cancel = true; Hide(); PausePreview(); } };
    StateChanged += (s, e) => { if (WindowState == WindowState.Minimized) PausePreview(); };
  }

  static bool IsLumniHost(Uri uri) {
    if (uri == null || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
    var host = uri.Host;
    return string.Equals(host, "app.lumni.live", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(host, "lumni.live", StringComparison.OrdinalIgnoreCase) ||
           host.EndsWith(".lumni.live", StringComparison.OrdinalIgnoreCase);
  }

  static bool IsAllowedAuthHost(Uri uri) {
    if (IsLumniHost(uri)) return true;
    if (uri == null || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
    var host = uri.Host;
    return string.Equals(host, "accounts.google.com", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(host, "appleid.apple.com", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(host, "www.facebook.com", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(host, "m.facebook.com", StringComparison.OrdinalIgnoreCase);
  }

  void ResetRoomTracking() {
    activeChannels.Clear();
    pendingLeaveRefs.Clear();
    hasMessages = false;
    hasHistoryLoad = false;
    PushRoomState();
  }

  void PushRoomState() {
    if (released) return;
    bool inRoom = hasHistoryLoad || activeChannels.Values.Any(set => set.Count > 0);
    string next = (inRoom && hasMessages) ? "live" : inRoom ? "room" : "open";
    if (next != lastSentState) {
      lastSentState = next;
      controller.Send(new { type = "room", value = next });
    }
  }

  async void PausePreview() {
    try {
      if (!released && IsLumniHost(view.Source) && view.CoreWebView2 != null)
        await view.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(media=>media.pause())");
    } catch (InvalidOperationException) { } catch (System.Runtime.InteropServices.COMException) { }
  }

  public async void Begin() {
    try {
      var envOpts = new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows");
      var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(MainWindow.Folder, "Lumni"), envOpts);
      if (released) return;
      await view.EnsureCoreWebView2Async(env);
      if (released) return;
      var web = view.CoreWebView2;
      web.Settings.IsWebMessageEnabled = false;
      web.Settings.IsPasswordAutosaveEnabled = false;
      web.Settings.IsGeneralAutofillEnabled = false;
      web.IsMuted = true;
      web.NewWindowRequested += (s, e) => {
        e.Handled = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && IsAllowedAuthHost(u)) web.Navigate(e.Uri);
      };
      web.NavigationStarting += (s, e) => { ResetRoomTracking(); };
      await web.AddScriptToExecuteOnDocumentCreatedAsync(VisibilityKeeperScript);
      if (released) return;
      await web.CallDevToolsProtocolMethodAsync("Network.enable", "{\"maxTotalBufferSize\":1048576,\"maxResourceBufferSize\":65536}");
      if (released) return;
      wsRecv = web.GetDevToolsProtocolEventReceiver("Network.webSocketFrameReceived");
      wsRecv.DevToolsProtocolEventReceived += OnWsReceived;
      wsSent = web.GetDevToolsProtocolEventReceiver("Network.webSocketFrameSent");
      wsSent.DevToolsProtocolEventReceived += OnWsSent;
      wsClosed = web.GetDevToolsProtocolEventReceiver("Network.webSocketClosed");
      wsClosed.DevToolsProtocolEventReceived += OnWsClosed;
      httpRecv = web.GetDevToolsProtocolEventReceiver("Network.responseReceived");
      httpRecv.DevToolsProtocolEventReceived += OnHttpReceived;
      PushRoomState();
      web.Navigate("https://app.lumni.live/");
    } catch (Exception) {
      if (!released) {
        MessageBox.Show(controller, "Lumni penceresi açılamadı. Microsoft Edge WebView2 Runtime kurulumunu ve internet bağlantını kontrol et.", "Lumni");
        controller.RoomFailed();
      }
    }
  }

  void OnWsSent(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released || !IsLumniHost(view.Source)) return;
    try {
      var wrapper = e.ParameterObjectAsJson;
      if (wrapper.Length > 65536 || wrapper.IndexOf("channelflow:", StringComparison.OrdinalIgnoreCase) < 0) return;
      var j = new JavaScriptSerializer { RecursionLimit = 12 };
      var data = j.Deserialize<Dictionary<string, object>>(wrapper);
      if (!data.TryGetValue("response", out var rObj) || !(rObj is Dictionary<string, object> response)) return;
      if (!response.TryGetValue("payloadData", out var pObj) || !(pObj is string raw)) return;
      int opcode = response.TryGetValue("opcode", out var opObj) ? Convert.ToInt32(opObj, CultureInfo.InvariantCulture) : 1;
      string reqId = data.TryGetValue("requestId", out var idObj) && idObj != null ? Convert.ToString(idObj, CultureInfo.InvariantCulture) : "";
      var frame = RoomMessages.ParseFrame(opcode, raw, true);
      if (frame.IsLeaveRequest) {
        if (frame.Ref.Length > 0) {
          if (pendingLeaveRefs.Count > 128) pendingLeaveRefs.Clear();
          pendingLeaveRefs.Add(reqId + ":" + frame.Ref);
        }
        if (activeChannels.TryGetValue(reqId, out var set)) {
          set.Remove(frame.Topic);
          if (set.Count == 0) activeChannels.Remove(reqId);
        }
        if (activeChannels.Count == 0) {
          hasHistoryLoad = false;
          hasMessages = false;
        }
        PushRoomState();
      }
    } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (KeyNotFoundException) { }
  }

  void OnWsReceived(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released || !IsLumniHost(view.Source)) return;
    try {
      var wrapper = e.ParameterObjectAsJson;
      if (wrapper.Length > 400000) return;
      bool interesting = wrapper.IndexOf("display_name", StringComparison.Ordinal) >= 0 ||
                         wrapper.IndexOf("channelflow:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         wrapper.IndexOf("channel_events", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         wrapper.IndexOf("\"opcode\":2", StringComparison.Ordinal) >= 0 ||
                         wrapper.IndexOf("\"opcode\": 2", StringComparison.Ordinal) >= 0;
      if (!interesting) return;

      var j = new JavaScriptSerializer { RecursionLimit = 12 };
      var data = j.Deserialize<Dictionary<string, object>>(wrapper);
      if (!data.TryGetValue("response", out var rObj) || !(rObj is Dictionary<string, object> response)) return;
      if (!response.TryGetValue("payloadData", out var pObj) || !(pObj is string raw)) return;
      int opcode = response.TryGetValue("opcode", out var opObj) ? Convert.ToInt32(opObj, CultureInfo.InvariantCulture) : 1;
      string reqId = data.TryGetValue("requestId", out var idObj) && idObj != null ? Convert.ToString(idObj, CultureInfo.InvariantCulture) : "";

      var frame = RoomMessages.ParseFrame(opcode, raw, false);

      if (frame.IsReply && frame.Ref.Length > 0 && pendingLeaveRefs.Remove(reqId + ":" + frame.Ref)) {
        return;
      }

      if (frame.Signal == RoomSignal.Joined && frame.Topic.Length > 0) {
        if (!activeChannels.TryGetValue(reqId, out var set)) {
          set = new HashSet<string>(StringComparer.Ordinal);
          activeChannels[reqId] = set;
        }
        set.Add(frame.Topic);
        PushRoomState();
      } else if (frame.Signal == RoomSignal.Left && frame.Topic.Length > 0) {
        if (activeChannels.TryGetValue(reqId, out var set)) {
          set.Remove(frame.Topic);
          if (set.Count == 0) activeChannels.Remove(reqId);
        }
        if (activeChannels.Count == 0) {
          hasHistoryLoad = false;
          hasMessages = false;
        }
        PushRoomState();
      } else if (frame.Signal == RoomSignal.Joined) {
        hasHistoryLoad = true;
        PushRoomState();
      }

      if (frame.Rows.Count > 0) {
        hasMessages = true;
        if (!hasHistoryLoad && activeChannels.Count == 0) hasHistoryLoad = true;
        PushRoomState();
        controller.Send(new { type = "lumni", rows = frame.Rows });
      }
    } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (KeyNotFoundException) { }
  }

  void OnWsClosed(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released) return;
    try {
      var j = new JavaScriptSerializer { RecursionLimit = 8 };
      var data = j.Deserialize<Dictionary<string, object>>(e.ParameterObjectAsJson);
      string reqId = data.TryGetValue("requestId", out var idObj) && idObj != null ? Convert.ToString(idObj, CultureInfo.InvariantCulture) : "";
      if (reqId.Length > 0 && activeChannels.Remove(reqId)) {
        if (activeChannels.Count == 0) { hasHistoryLoad = false; hasMessages = false; }
        PushRoomState();
      }
    } catch (ArgumentException) { } catch (InvalidOperationException) { }
  }

  void OnHttpReceived(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released || !IsLumniHost(view.Source)) return;
    try {
      var wrapper = e.ParameterObjectAsJson;
      if (wrapper.IndexOf("read_channel_events", StringComparison.OrdinalIgnoreCase) < 0) return;
      var j = new JavaScriptSerializer { RecursionLimit = 8 };
      var data = j.Deserialize<Dictionary<string, object>>(wrapper);
      if (!data.TryGetValue("response", out var rObj) || !(rObj is Dictionary<string, object> resp)) return;
      int status = resp.TryGetValue("status", out var sObj) ? Convert.ToInt32(sObj, CultureInfo.InvariantCulture) : 0;
      string url = resp.TryGetValue("url", out var uObj) ? uObj as string ?? "" : "";
      if (status >= 200 && status < 300 && url.IndexOf("/rpc/read_channel_events", StringComparison.OrdinalIgnoreCase) >= 0) {
        hasHistoryLoad = true;
        PushRoomState();
      }
    } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { }
  }

  public void Release() {
    released = true;
    if (wsRecv != null) wsRecv.DevToolsProtocolEventReceived -= OnWsReceived;
    if (wsSent != null) wsSent.DevToolsProtocolEventReceived -= OnWsSent;
    if (wsClosed != null) wsClosed.DevToolsProtocolEventReceived -= OnWsClosed;
    if (httpRecv != null) httpRecv.DevToolsProtocolEventReceived -= OnHttpReceived;
    try { view.Dispose(); } catch { }
    try { Close(); } catch { }
  }
 }
}
