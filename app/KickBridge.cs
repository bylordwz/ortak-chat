using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace OrtakChat {
 internal sealed class KickAvatarJob {
  public string MsgId = "";
  public string Slug = "";
  public string User = "";
 }

 internal sealed class KickFrameResult {
  public bool Subscribed;
  public readonly List<object> Rows = new List<object>();
  public readonly List<KickAvatarJob> AvatarJobs = new List<KickAvatarJob>();
 }

 internal static class KickMessages {
  static readonly Regex EmoteRx = new Regex(@"\[emote:(\d+):([^\]]+)\]", RegexOptions.Compiled);
  static readonly Regex SpaceRx = new Regex(@"\s+", RegexOptions.Compiled);
  static readonly Regex SlugRx = new Regex("^[a-z0-9_-]{1,32}$", RegexOptions.Compiled);

  static string Value(Dictionary<string, object> d, string key) {
    if (d == null || !d.TryGetValue(key, out var v) || v == null) return "";
    if (v is string s) return s;
    if (v is int || v is long || v is short || v is byte || v is decimal || v is double)
      return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
    return "";
  }

  static string Limit(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n));

  static string SafeHttps(string url) {
    if (string.IsNullOrWhiteSpace(url)) return "";
    var u = url.Trim();
    return u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && u.Length < 1500 ? u : "";
  }

  static string NormalizeSlug(string raw) {
    if (string.IsNullOrWhiteSpace(raw)) return "";
    var s = raw.Trim().ToLowerInvariant().Replace(' ', '_');
    return SlugRx.IsMatch(s) ? s : "";
  }

  static void ReadIdentity(Dictionary<string, object> sender, out bool mod, out int level, out string[] tags) {
    mod = false;
    level = 0;
    var tagList = new List<string>();
    tags = new string[0];
    if (sender == null || !sender.TryGetValue("identity", out var idObj) || !(idObj is Dictionary<string, object> id)) return;

    void ConsiderTag(string key) {
      if (tagList.Count >= 3) return;
      string label = key == "vip" ? "VIP" : key == "og" ? "OG" : key == "founder" ? "KURUCU" : "";
      if (label.Length > 0 && !tagList.Contains(label)) tagList.Add(label);
    }

    if (id.TryGetValue("badges", out var bObj) && bObj is IList badges) {
      foreach (var item in badges) {
        if (!(item is Dictionary<string, object> b)) continue;
        var t = Value(b, "type").ToLowerInvariant();
        if (t == "moderator" || t == "broadcaster" || t == "staff") mod = true;
        else ConsiderTag(t);
      }
    }

    if (id.TryGetValue("badges_v2", out var b2Obj) && b2Obj is IList badges2) {
      foreach (var item in badges2) {
        if (!(item is Dictionary<string, object> b)) continue;
        var name = Value(b, "name").ToLowerInvariant();
        if (name == "moderator" || name == "broadcaster" || name == "staff") mod = true;
        else if (name == "level" && b.TryGetValue("metadata", out var mObj) && mObj is Dictionary<string, object> meta) {
          if (int.TryParse(Value(meta, "level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lv) && lv > level) {
            level = lv;
          }
        } else {
          ConsiderTag(name);
        }
      }
    }
    tags = tagList.ToArray();
  }

  static Dictionary<string, object> ParsePayloadData(object rawData, JavaScriptSerializer js) {
    if (rawData is Dictionary<string, object> dd) return dd;
    if (rawData is string ds && ds.Length > 1 && ds.Length <= 262144) {
      try { return js.DeserializeObject(ds) as Dictionary<string, object>; }
      catch (ArgumentException) { } catch (InvalidOperationException) { }
    }
    return null;
  }

  internal static KickFrameResult ParseCentrifugoFrame(string raw, Func<string, string> avatarLookup = null) {
    var result = new KickFrameResult();
    if (string.IsNullOrEmpty(raw) || raw.Length > 360000) return result;

    var js = new JavaScriptSerializer { RecursionLimit = 24, MaxJsonLength = 262144 };
    var lines = raw.Split('\n');
    foreach (var part in lines) {
      if (result.Rows.Count >= 50) break;
      var line = part.Trim();
      if (line.Length < 2 || line[0] != '{') continue;

      Dictionary<string, object> obj;
      try { obj = js.DeserializeObject(line) as Dictionary<string, object>; }
      catch (ArgumentException) { continue; }
      catch (InvalidOperationException) { continue; }
      if (obj == null) continue;

      if (obj.ContainsKey("subscribe") && !obj.ContainsKey("error")) {
        result.Subscribed = true;
      }

      Dictionary<string, object> evtObj = null;
      if (obj.TryGetValue("push", out var pushObj) && pushObj is Dictionary<string, object> push &&
          push.TryGetValue("pub", out var pubObj) && pubObj is Dictionary<string, object> pub &&
          pub.TryGetValue("data", out var pubDataObj) && pubDataObj is Dictionary<string, object> pubData) {
        evtObj = pubData;
      } else if (obj.ContainsKey("event") && obj.ContainsKey("data")) {
        evtObj = obj;
      }
      if (evtObj == null) continue;

      var evtName = Value(evtObj, "event");
      if (evtName.Length == 0) continue;
      evtObj.TryGetValue("data", out var rawData);
      var data = ParsePayloadData(rawData, js);
      if (data == null) continue;

      if(evtName.EndsWith("MessageDeletedEvent",StringComparison.OrdinalIgnoreCase)){
        var deleted=Value(data,"message_id");
        if(deleted.Length==0&&data.TryGetValue("message",out var target)&&target is Dictionary<string,object> old)deleted=Value(old,"id");
        if(deleted.Length>0)result.Rows.Add(new{kind="delete",id=Limit("kk-"+deleted,256)});
        continue;
      }
      if (evtName.EndsWith("ChatMessageEvent", StringComparison.OrdinalIgnoreCase)) {
        var sender = data.TryGetValue("sender", out var sObj) ? sObj as Dictionary<string, object> : null;
        var user = Limit(Value(sender, "username"), 50);
        if (user.Length == 0) user = "İzleyici";
        var slug = NormalizeSlug(Value(sender, "slug"));
        if (slug.Length == 0) slug = NormalizeSlug(user);

        var content = Value(data, "content");
        string media = "", mediaKind = "";
        var emoteMatches = EmoteRx.Matches(content);
        var plainOnly = SpaceRx.Replace(EmoteRx.Replace(content, " "), " ").Trim();
        var emotesList = new List<object>();
        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        string cleanText = plainOnly;
        if (emoteMatches.Count == 1 && plainOnly.Length == 0) {
          media = "https://files.kick.com/emotes/" + emoteMatches[0].Groups[1].Value + "/fullsize";
          mediaKind = "gif";
          cleanText = "";
        } else if (emoteMatches.Count > 0) {
          cleanText = SpaceRx.Replace(EmoteRx.Replace(content, m => {
            var emId = m.Groups[1].Value;
            var emName = m.Groups[2].Value.Trim().Replace(' ', '_');
            if (emName.Length == 0) emName = "emote";
            var code = ":" + Limit(emName, 30) + ":";
            if (seenCodes.Count < 12 && seenCodes.Add(code)) {
              emotesList.Add(new { code, url = "https://files.kick.com/emotes/" + emId + "/fullsize" });
            }
            return " " + code + " ";
          }), " ").Trim();
        }
        if (data.TryGetValue("metadata", out var metaObj) && metaObj is Dictionary<string, object> meta &&
            meta.TryGetValue("original_sender", out var osObj) && osObj is Dictionary<string, object> origSender) {
          var origName = Value(origSender, "username");
          if (origName.Length > 0) {
            var origHandle = origName.Trim().TrimStart('@').Replace(' ', '_');
            if (origHandle.Length > 0 && cleanText.IndexOf("@" + origHandle, StringComparison.OrdinalIgnoreCase) < 0) {
              cleanText = "@" + origHandle + (cleanText.Length > 0 ? " " + cleanText : "");
            }
          }
        }
        if (cleanText.Length == 0 && media.Length == 0 && emotesList.Count == 0) continue;

        ReadIdentity(sender, out var mod, out var level, out var tags);

        var avatar = SafeHttps(Value(sender, "profile_pic"));
        if (avatar.Length == 0) avatar = SafeHttps(Value(sender, "profilepic"));
        if (avatar.Length == 0 && slug.Length > 0 && avatarLookup != null) {
          avatar = SafeHttps(avatarLookup(slug));
        }

        var rawId = Value(data, "id");
        var safeId = Limit(rawId.Length > 0 ? "kk-" + rawId : "kk-" + Guid.NewGuid().ToString("N"), 256);

        result.Rows.Add(new {
          kind = "chat",
          id = safeId,
          user,
          text = Limit(cleanText, 500),
          level,
          mod,
          tags,
          emotes = emotesList.ToArray(),
          avatar,
          media,
          mediaKind,
          mediaPending = false
        });

        if (avatar.Length == 0 && slug.Length > 0) {
          result.AvatarJobs.Add(new KickAvatarJob { MsgId = safeId, Slug = slug, User = user });
        }
      } else if (evtName.EndsWith("SubscriptionEvent", StringComparison.OrdinalIgnoreCase)) {
        var user = Limit(Value(data, "username"), 50);
        if (user.Length == 0) user = "İzleyici";
        var slug = NormalizeSlug(user);
        int.TryParse(Value(data, "months"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var months);
        var text = months > 1 ? "🎁 Abone oldu (" + months + " ay)" : "🎁 Abone oldu";
        var avatar = slug.Length > 0 && avatarLookup != null ? SafeHttps(avatarLookup(slug)) : "";
        var safeId = Limit("kk-sub-" + (Value(data, "id") is string sid && sid.Length > 0 ? sid : Guid.NewGuid().ToString("N")), 256);
        result.Rows.Add(new {
          kind = "gift", id = safeId, user, text, level = 0, mod = false,
          avatar, media = "", mediaKind = "", mediaPending = false
        });
        if (avatar.Length == 0 && slug.Length > 0) {
          result.AvatarJobs.Add(new KickAvatarJob { MsgId = safeId, Slug = slug, User = user });
        }
      } else if (evtName.EndsWith("GiftedSubscriptionsEvent", StringComparison.OrdinalIgnoreCase)) {
        var user = Limit(Value(data, "gifter_username"), 50);
        if (user.Length == 0) user = "Destekçi";
        var slug = NormalizeSlug(user);
        int count = data.TryGetValue("gifted_usernames", out var gObj) && gObj is IList gl ? gl.Count : 0;
        var text = count > 0 ? "🎁 " + count + " abonelik hediye etti" : "🎁 Abonelik hediye etti";
        var avatar = slug.Length > 0 && avatarLookup != null ? SafeHttps(avatarLookup(slug)) : "";
        var safeId = Limit("kk-gsub-" + Guid.NewGuid().ToString("N"), 256);
        result.Rows.Add(new {
          kind = "gift", id = safeId, user, text, level = 0, mod = false,
          avatar, media = "", mediaKind = "", mediaPending = false
        });
        if (avatar.Length == 0 && slug.Length > 0) {
          result.AvatarJobs.Add(new KickAvatarJob { MsgId = safeId, Slug = slug, User = user });
        }
      } else if (evtName.IndexOf("KicksGifted", StringComparison.OrdinalIgnoreCase) >= 0) {
        var sender = data.TryGetValue("sender", out var sObj) ? sObj as Dictionary<string, object> : null;
        var gift = data.TryGetValue("gift", out var gObj) ? gObj as Dictionary<string, object> : null;
        var user = Limit(Value(sender, "username"), 50);
        if (user.Length == 0) user = Limit(Value(data, "sender_username"), 50);
        if (user.Length == 0) user = Limit(Value(data, "username"), 50);
        if (user.Length == 0) user = "Destekçi";
        var slug = NormalizeSlug(Value(sender, "slug"));
        if (slug.Length == 0) slug = NormalizeSlug(user);
        var giftName = Value(gift, "name");
        if (giftName.Length == 0) giftName = Value(data, "gift_name");
        var amount = Value(gift, "amount");
        if (amount.Length == 0) amount = Value(data, "amount");
        var text = "🎁 " + (giftName.Length > 0 ? giftName : "Kicks") + (amount.Length > 0 ? " (" + amount + ")" : "");
        var avatar = slug.Length > 0 && avatarLookup != null ? SafeHttps(avatarLookup(slug)) : "";
        var safeId = Limit("kk-gift-" + (Value(data, "id") is string gid && gid.Length > 0 ? gid : Guid.NewGuid().ToString("N")), 256);
        result.Rows.Add(new {
          kind = "gift", id = safeId, user, text = Limit(text, 500), level = 0, mod = false,
          avatar, media = "", mediaKind = "", mediaPending = false
        });
        if (avatar.Length == 0 && slug.Length > 0) {
          result.AvatarJobs.Add(new KickAvatarJob { MsgId = safeId, Slug = slug, User = user });
        }
      }
    }
    return result;
  }
 }

 internal sealed class KickChannelWindow : Window {
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);

  static readonly string KickScript = @"
(()=>{
  if(!/(^|\.)kick\.com$/i.test(location.hostname))return;
  try{
    Object.defineProperty(document,'hidden',{get:()=>false,configurable:true});
    Object.defineProperty(document,'visibilityState',{get:()=>'visible',configurable:true});
    document.addEventListener('visibilitychange',e=>{if(e.isTrusted)e.stopImmediatePropagation();},true);
  }catch{}
  const cache=new Map(), pending=new Map(), queue=[];
  let active=0;
  function remember(slug,url){
    if(cache.size>=300)cache.delete(cache.keys().next().value);
    cache.set(slug,url);
  }
  function pump(){
    while(active<2&&queue.length){
      const item=queue.shift();
      active++;
      fetch('https://kick.com/api/v2/channels/'+encodeURIComponent(item.slug))
        .then(r=>r.ok?r.json():null)
        .then(j=>{
          const pic=(j&&j.user&&typeof j.user.profile_pic==='string'&&/^https:\/\//i.test(j.user.profile_pic))?j.user.profile_pic:'';
          remember(item.slug,pic);
          const waiters=pending.get(item.slug)||[];
          pending.delete(item.slug);
          if(pic){
            for(const w of waiters){
              try{window.chrome.webview.postMessage(JSON.stringify({kind:'avatar',slug:item.slug,id:w.msgId,user:w.user,avatar:pic}));}catch{}
            }
          }
        })
        .catch(()=>{remember(item.slug,'');pending.delete(item.slug);})
        .finally(()=>{active--;pump();});
    }
  }
  window.__ortakKickAvatar=function(slug,msgId,user){
    if(!slug||typeof slug!=='string')return;
    if(cache.has(slug)){
      const pic=cache.get(slug);
      if(pic){try{window.chrome.webview.postMessage(JSON.stringify({kind:'avatar',slug,id:msgId,user,avatar:pic}));}catch{}}
      return;
    }
    const list=pending.get(slug);
    if(list){list.push({msgId,user});return;}
    pending.set(slug,[{msgId,user}]);
    queue.push({slug});
    pump();
  };
})();
";

  readonly MainWindow controller;
  readonly string slug;
  readonly Dictionary<string, string> avatarCache;
  readonly HashSet<string> avatarRequested;
  readonly WebView2 view = new WebView2();
  readonly JavaScriptSerializer js = new JavaScriptSerializer { RecursionLimit = 16, MaxJsonLength = 512 * 1024 };
  readonly DispatcherTimer connectTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
  readonly DispatcherTimer retryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
  CoreWebView2DevToolsProtocolEventReceiver wsRecv, wsClosed;
  bool released, subscribed;
  string lastStatus = "";

  public KickChannelWindow(MainWindow main, string channelSlug, Dictionary<string, string> sharedAvatars, HashSet<string> requestedAvatars) {
    controller = main;
    slug = channelSlug;
    avatarCache = sharedAvatars;
    avatarRequested = requestedAvatars;
    Title = "Kick · " + slug;
    Width = 1; Height = 1; Left = -32000; Top = -32000;
    WindowStyle = WindowStyle.None;
    AllowsTransparency = true;
    Opacity = 0;
    ShowInTaskbar = false;
    ShowActivated = false;
    Focusable = false;
    Content = view;
    SourceInitialized += (s, e) => {
      var h = new WindowInteropHelper(this).Handle;
      int ex = GetWindowLong(h, -20);
      SetWindowLong(h, -20, ex | 0x00000080 | 0x08000000); // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
    };
    connectTimer.Tick += (s, e) => {
      connectTimer.Stop();
      if (!released && !subscribed) {
        Report("offline");
        retryTimer.Start();
      }
    };
    retryTimer.Tick += (s, e) => {
      retryTimer.Stop();
      if (!released && !subscribed && view.CoreWebView2 != null) {
        Report("waiting");
        connectTimer.Start();
        try { view.CoreWebView2.Navigate("https://kick.com/popout/" + Uri.EscapeDataString(slug) + "/chat"); } catch { }
      }
    };
  }

  static bool IsKickHost(Uri uri) {
    if (uri == null || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
    var host = uri.Host;
    return string.Equals(host, "kick.com", StringComparison.OrdinalIgnoreCase) ||
           host.EndsWith(".kick.com", StringComparison.OrdinalIgnoreCase);
  }

  void Report(string status) {
    if (released || lastStatus == status) return;
    lastStatus = status;
    controller.Send(new { type = "kick-status", account = slug, value = status });
  }

  string LookupAvatar(string userSlug) {
    return avatarCache.TryGetValue(userSlug, out var url) ? url : "";
  }

  public async void Begin(Task<CoreWebView2Environment> envTask) {
    Report("waiting");
    try {
      var env = await envTask;
      if (released) return;
      await view.EnsureCoreWebView2Async(env);
      if (released) return;
      var web = view.CoreWebView2;
      web.IsMuted = true;
      web.Settings.IsWebMessageEnabled = true;
      web.Settings.IsPasswordAutosaveEnabled = false;
      web.Settings.IsGeneralAutofillEnabled = false;
      web.NewWindowRequested += (s, e) => { e.Handled = true; };
      web.NavigationStarting += (s, e) => {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) || !IsKickHost(u)) e.Cancel = true;
      };
      web.WebMessageReceived += OnWebMessage;
      await web.AddScriptToExecuteOnDocumentCreatedAsync(KickScript);
      if (released) return;
      await web.CallDevToolsProtocolMethodAsync("Network.enable", "{\"maxTotalBufferSize\":524288,\"maxResourceBufferSize\":32768}");
      if (released) return;
      wsRecv = web.GetDevToolsProtocolEventReceiver("Network.webSocketFrameReceived");
      wsRecv.DevToolsProtocolEventReceived += OnWsReceived;
      wsClosed = web.GetDevToolsProtocolEventReceiver("Network.webSocketClosed");
      wsClosed.DevToolsProtocolEventReceived += OnWsClosed;
      connectTimer.Start();
      web.Navigate("https://kick.com/popout/" + Uri.EscapeDataString(slug) + "/chat");
    } catch {
      if (!released) Report("error");
    }
  }

  void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e) {
    if (released || !IsKickHost(view.Source)) return;
    try {
      var raw = e.TryGetWebMessageAsString();
      if (string.IsNullOrEmpty(raw) || raw.Length > 4096) return;
      var msg = js.Deserialize<Dictionary<string, object>>(raw);
      if (msg == null || !msg.TryGetValue("kind", out var kObj) || !Equals(kObj, "avatar")) return;
      var userSlug = msg.TryGetValue("slug", out var sObj) ? sObj as string ?? "" : "";
      var id = msg.TryGetValue("id", out var iObj) ? iObj as string ?? "" : "";
      var user = msg.TryGetValue("user", out var uObj) ? uObj as string ?? "" : "";
      var avatar = msg.TryGetValue("avatar", out var aObj) ? aObj as string ?? "" : "";
      if (avatar.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
        if (userSlug.Length > 0) {
          if (avatarCache.Count > 500) avatarCache.Clear();
          avatarCache[userSlug] = avatar;
        }
        controller.Send(new { type = "avatar", id, user, avatar });
      }
    } catch { }
  }

  async void TriggerAvatars(List<KickAvatarJob> jobs) {
    if (released || jobs == null || jobs.Count == 0 || view.CoreWebView2 == null) return;
    foreach (var job in jobs) {
      if (avatarCache.ContainsKey(job.Slug)) continue;
      if (avatarRequested.Count > 600) avatarRequested.Clear();
      bool first = avatarRequested.Add(job.Slug);
      if (!first) continue;
      try {
        var script = "window.__ortakKickAvatar&&window.__ortakKickAvatar(" +
                     js.Serialize(job.Slug) + "," + js.Serialize(job.MsgId) + "," + js.Serialize(job.User) + ");";
        await view.CoreWebView2.ExecuteScriptAsync(script);
      } catch { }
    }
  }

  void OnWsReceived(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released || !IsKickHost(view.Source)) return;
    try {
      var wrapper = e.ParameterObjectAsJson;
      if (wrapper.Length > 400000) return;
      if (wrapper.IndexOf("ChatMessageEvent", StringComparison.OrdinalIgnoreCase) < 0 &&
          wrapper.IndexOf("MessageDeletedEvent", StringComparison.OrdinalIgnoreCase) < 0 &&
          wrapper.IndexOf("Subscription", StringComparison.OrdinalIgnoreCase) < 0 &&
          wrapper.IndexOf("KicksGifted", StringComparison.OrdinalIgnoreCase) < 0 &&
          wrapper.IndexOf("\"subscribe\"", StringComparison.Ordinal) < 0) return;

      var data = js.Deserialize<Dictionary<string, object>>(wrapper);
      if (!data.TryGetValue("response", out var rObj) || !(rObj is Dictionary<string, object> resp)) return;
      if (!resp.TryGetValue("payloadData", out var pObj) || !(pObj is string raw)) return;
      int opcode = resp.TryGetValue("opcode", out var opObj) ? Convert.ToInt32(opObj, CultureInfo.InvariantCulture) : 1;
      if (opcode != 1) return;

      var frame = KickMessages.ParseCentrifugoFrame(raw, LookupAvatar);
      if (frame.Subscribed || frame.Rows.Count > 0) {
        subscribed = true;
        connectTimer.Stop();
        retryTimer.Stop();
        Report("live");
      }
      if (frame.Rows.Count > 0) {
        controller.Send(new { type = "kick", channel = slug, rows = frame.Rows });
        if (frame.AvatarJobs.Count > 0) TriggerAvatars(frame.AvatarJobs);
      }
    } catch { }
  }

  void OnWsClosed(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e) {
    if (released) return;
    if (subscribed) {
      subscribed = false;
      Report("waiting");
      connectTimer.Start();
    }
  }

  public void Release() {
    released = true;
    connectTimer.Stop();
    retryTimer.Stop();
    if (wsRecv != null) wsRecv.DevToolsProtocolEventReceived -= OnWsReceived;
    if (wsClosed != null) wsClosed.DevToolsProtocolEventReceived -= OnWsClosed;
    try { if (view.CoreWebView2 != null) view.CoreWebView2.WebMessageReceived -= OnWebMessage; } catch { }
    try { view.Dispose(); } catch { }
    try { Close(); } catch { }
  }
 }

 internal sealed class KickBridge {
  readonly MainWindow controller;
  readonly Dictionary<string, KickChannelWindow> channels = new Dictionary<string, KickChannelWindow>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string, string> avatarCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> avatarRequested = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  Task<CoreWebView2Environment> envTask;

  public KickBridge(MainWindow main) { controller = main; }

  Task<CoreWebView2Environment> EnsureEnv() {
    if (envTask == null || envTask.IsFaulted || envTask.IsCanceled) {
      var opts = new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows");
      envTask = CoreWebView2Environment.CreateAsync(null, Path.Combine(MainWindow.Folder, "Kick"), opts);
    }
    return envTask;
  }

  public void Sync(IEnumerable<string> accounts) {
    var desired = new HashSet<string>(
      (accounts ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToLowerInvariant()).Take(2),
      StringComparer.OrdinalIgnoreCase
    );
    foreach (var existing in channels.Keys.ToList()) {
      if (!desired.Contains(existing)) {
        channels[existing].Release();
        channels.Remove(existing);
      }
    }
    if (desired.Count == 0) return;
    var env = EnsureEnv();
    foreach (var slug in desired) {
      if (!channels.ContainsKey(slug)) {
        var win = new KickChannelWindow(controller, slug, avatarCache, avatarRequested);
        channels[slug] = win;
        win.Show();
        win.Begin(env);
      }
    }
  }

  public void ReleaseAll() {
    foreach (var win in channels.Values.ToList()) win.Release();
    channels.Clear();
  }
 }
}
