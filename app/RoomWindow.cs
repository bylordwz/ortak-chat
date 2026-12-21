using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace OrtakChat {
 internal enum RoomSignal { None, Joined, Left }

 internal sealed class MediaJob {
  public string MsgId = "";
  public string MediaId = "";
  public string MediaTur = "";
 }

 internal sealed class FrameResult {
  public RoomSignal Signal;
  public string Topic = "";
  public string Ref = "";
  public bool IsJoinRequest;
  public bool IsLeaveRequest;
  public bool IsReply;
  public readonly List<object> Rows = new List<object>();
  public readonly List<MediaJob> MediaJobs = new List<MediaJob>();
 }

 // Only public room comments, gifts, and public room media go to the local renderer.
 internal static class RoomMessages {
  static readonly Regex UuidRx = new Regex("^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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

  static bool Flag(Dictionary<string,object> d,string key){
    if(!d.TryGetValue(key,out var value))return false;
    return Equals(value,true)||Value(d,key)=="1"||string.Equals(Value(d,key),"true",StringComparison.OrdinalIgnoreCase);
  }

  static string Limit(string s, int n) => s.Length <= n ? s : s.Substring(0, n);

  static bool IsVisualMediaType(string mt, out string mediaKind) {
    mediaKind = "";
    if (string.IsNullOrWhiteSpace(mt)) return false;
    var low = mt.Trim().ToLowerInvariant();
    if (low == "gif" || low == "klipy") { mediaKind = "gif"; return true; }
    if (low == "foto" || low == "resim" || low == "image") { mediaKind = "image"; return true; }
    return false;
  }

  // The public channel pin is a separate snapshot. An empty list means unpin.
  internal static bool TryPin(string json, out object row) {
    row = null;
    if (string.IsNullOrWhiteSpace(json) || json.Length > 32768) return false;
    try {
      var parser = new JavaScriptSerializer { RecursionLimit = 12, MaxJsonLength = 32768 };
      if (!(parser.DeserializeObject(json) is object[] list)) return false;
      if (list.Length == 0) return true;
      if (list.Length != 1 || !(list[0] is Dictionary<string, object> d) ||
          Value(d, "id").Length == 0 || Value(d, "display_name").Length == 0 ||
          string.IsNullOrWhiteSpace(Value(d, "content"))) return false;
      var rows = new List<object>();
      Collect(d, rows, null, 0);
      if (rows.Count != 1) return false;
      row = rows[0];
      return true;
    } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; }
  }

  internal static void Collect(object obj, List<object> output, List<MediaJob> jobs, int depth) {
    if (depth > 12 || obj == null || output.Count >= 50) return;
    if (obj is Dictionary<string, object> d) {
      if (d.ContainsKey("recipient_id") || d.ContainsKey("receiver_id") || d.ContainsKey("sender_id") ||
          d.ContainsKey("private_message") || d.ContainsKey("conversation_id") ||
          (d.ContainsKey("is_private") && Equals(d["is_private"], true))) return;

      var name = Value(d, "display_name");
      var type = Value(d, "type");
      if (type == "") type = Value(d, "kind");
      var eventName = Value(d,"event");
      if(eventName=="")eventName=Value(d,"olay");
      if (type=="DELETE" || type=="delete" || type=="delete_message" || type=="message_deleted" || type=="mesaj_sil" ||
          eventName=="message_deleted" || eventName=="mesaj_sil" || eventName=="delete_message") {
        string deleted=Value(d,"message_id");
        if(deleted.Length==0)deleted=Value(d,"mesaj_id");
        foreach(var key in new[]{"old_record","old","payload","yuk","data"}){
          if(d.TryGetValue(key,out var previous)&&previous is Dictionary<string,object> old){
            if(deleted.Length==0)deleted=Value(old,"message_id");
            if(deleted.Length==0)deleted=Value(old,"id");
          }
        }
        if(deleted.Length==0)deleted=Value(d,"id");
        if(deleted.Length>0)output.Add(new{kind="delete",id=Limit(deleted,256)});
        return;
      }
      if (name.Length != 0) {
        string kind = "chat", text = "", mediaKind = "";
        bool mediaPending = false, hasTarget = false;
        string mediaId = Value(d, "medya_id");
        string mediaTur = Value(d, "medya_tur");

        if (type == "" || type == "message" || type == "chat") {
          text = Value(d, "content");
          var replyTo = Value(d, "reply_to_name");
          if (replyTo.Length == 0 && (Value(d, "reply_to_id").Length > 0 || Value(d, "mention_user_id").Length > 0))
            replyTo = Value(d, "hedef_ad");
          if (replyTo.Length == 0) replyTo = Value(d, "yanit_isim");
          if (replyTo.Length == 0) replyTo = Value(d, "reply_user");
          if (replyTo.Length == 0) replyTo = Value(d, "reply_display_name");
          if (replyTo.Length == 0) replyTo = Value(d, "yanit_kullanici");
          if (replyTo.Length == 0) replyTo = Value(d, "yanitlanan_kisi");
          if (replyTo.Length == 0) replyTo = Value(d, "target_user");
          if (replyTo.Length == 0) replyTo = Value(d, "mention");
          if (replyTo.Length == 0) {
            foreach (var rk in new[] { "reply_to", "yanit", "parent_message", "reply", "at_user", "referenced_message" }) {
              if (d.TryGetValue(rk, out var ro) && ro is Dictionary<string, object> rd) {
                replyTo = Value(rd, "display_name");
                if (replyTo.Length == 0) replyTo = Value(rd, "username");
                if (replyTo.Length == 0) replyTo = Value(rd, "name");
                if (replyTo.Length > 0) break;
              }
            }
          }
          if (replyTo.Length > 0) {
            hasTarget = true;
            var handle = replyTo.Trim().TrimStart('@').Replace(' ', '_');
            if (handle.Length > 0 && text.IndexOf("@" + handle, StringComparison.OrdinalIgnoreCase) < 0) {
              text = "@" + handle + (string.IsNullOrWhiteSpace(text) ? "" : " " + text);
            }
          }
          if (mediaId.Length > 0 && IsVisualMediaType(mediaTur, out var mk)) {
            mediaKind = mk;
            mediaPending = true;
          } else if (string.IsNullOrWhiteSpace(text) && mediaId.Length > 0) {
            var low = mediaTur.Trim().ToLowerInvariant();
            text = low == "ses" ? "[Sesli mesaj]" : low == "video" ? "[Video]" : low == "dosya" ? "[Dosya]" : "[Medya]";
          }
        } else if (type == "mektup") {
          var body = Value(d, "content");
          if (!string.IsNullOrWhiteSpace(body)) text = "✉️ " + body;
          if (mediaId.Length > 0 && IsVisualMediaType(mediaTur, out var mk)) {
            mediaKind = mk;
            mediaPending = true;
          }
        } else if (type == "cheers" || type == "gift" || type == "yumurta_verildi" || type == "pro_gift" || type == "zarf") {
          kind = "gift";
          if (type == "pro_gift") {
            var rawMonths = Value(d, "content");
            text = "🎁 Pro hediyesi" + (int.TryParse(rawMonths, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mo) && mo > 0 ? " (" + mo + " ay)" : "");
          } else if (type == "zarf") {
            text = "🎁 Zarf";
          } else {
            var label = type == "yumurta_verildi" ? "Yumurta" : GiftLabel(Value(d, "gift"));
            text = "🎁 " + label;
          }
        } else {
          return;
        }
        if (string.IsNullOrWhiteSpace(text) && !mediaPending) return;

        var avatar = Value(d, "avatar_url");
        if (avatar.Length == 0) avatar = Value(d, "avatar");
        if (avatar.Length == 0) {
          var uid = Value(d, "user_id").Trim();
          if (UuidRx.IsMatch(uid)) avatar = "https://app.lumni.live/api/kisi-foto/" + uid.ToLowerInvariant();
        }
        int.TryParse(Value(d, "level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var level);
        var role = Value(d, "role").Trim().ToLowerInvariant();
        if(role=="")role=Value(d,"rol").Trim().ToLowerInvariant();
        bool isAdmin=role=="admin"||role=="administrator"||role=="yonetici"||role=="yönetici"||
          Flag(d,"is_admin")||Flag(d,"admin");
        var id = Value(d, "id");
        if (id.Length == 0) {
          var ca = Value(d, "created_at");
          id = ca.Length > 0 ? ca + "-" + name + "-" + (mediaId.Length > 0 ? mediaId : text) : ("lm-" + Guid.NewGuid().ToString("N"));
        }
        var safeId = Limit(id, 256);
        var tags = new List<string>();
        var customTag = Value(d, "etiket");
        if (customTag.Length == 0) customTag = Value(d, "tag");
        if (customTag.Length == 0) customTag = Value(d, "unvan");
        if (customTag.Length > 0) tags.Add(Limit(customTag.Trim(), 20));
        if (d.TryGetValue("etiketler", out var etObj) && etObj is IList etList) {
          foreach (var item in etList) {
            if (item is string ts && !string.IsNullOrWhiteSpace(ts) && tags.Count < 3) tags.Add(Limit(ts.Trim(), 20));
          }
        }
        output.Add(new {
          kind, id = safeId, text = Limit(text, 500), user = Limit(name, 50), level,
          avatar = Limit(avatar, 1499), mod = isAdmin || role == "5" || role == "10" || role=="mod" || role=="moderator" || Flag(d,"is_mod")||Flag(d,"is_moderator"),
          tags = tags.ToArray(),
          userId = kind == "gift" ? Limit(Value(d,"user_id"),128) : "",
          hasTarget, replyId = Limit(Value(d,"reply_to_id"),256),
          giftCount = Value(d,"adet"), comboId = Limit(Value(d,"kombo"),128),
          comboTotal = Value(d,"kombo_toplam"),
          media = "", mediaKind, mediaPending
        });
        if (mediaPending && jobs != null && mediaId.Length > 0) {
          jobs.Add(new MediaJob { MsgId = safeId, MediaId = mediaId, MediaTur = mediaTur.Trim().ToLowerInvariant() });
        }
        return;
      }

      foreach (var key in ContainerKeys) {
        if (d.TryGetValue(key, out var item)) Collect(item, output, jobs, depth + 1);
      }
    } else if (obj is IList list) {
      foreach (var item in list) Collect(item, output, jobs, depth + 1);
    }
  }

  static void ParseJsonObjects(string text, List<object> output, List<MediaJob> jobs) {
    if (string.IsNullOrEmpty(text) || text.Length > 262144) return;
    var reader = new JavaScriptSerializer { RecursionLimit = 32, MaxJsonLength = 262144 };
    int first = text.IndexOfAny(new[] { '{', '[' });
    if (first >= 0) {
      try {
        Collect(reader.DeserializeObject(text.Substring(first)), output, jobs, 0);
        if (output.Count > 0) return;
      } catch (ArgumentException) { } catch (InvalidOperationException) { }
    }
    int idx = text.IndexOf('{');
    while (idx >= 0 && output.Count < 50) {
      var candidate = ExtractBalancedObject(text, idx);
      if (candidate.Length > 0) {
        if (candidate.IndexOf("\"display_name\"", StringComparison.Ordinal) >= 0) {
          try { Collect(reader.DeserializeObject(candidate), output, jobs, 0); }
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

      // Supabase Realtime v2 binary userBroadcast (kind=4)
      if (bytes.Length >= 5 && bytes[0] == 4) {
        int topicLen = bytes[1], eventLen = bytes[2], metaLen = bytes[3], encoding = bytes[4];
        int offset = 5;
        if (offset + topicLen + eventLen + metaLen <= bytes.Length) {
          string topic = Encoding.UTF8.GetString(bytes, offset, topicLen);
          var binaryEvent=Encoding.UTF8.GetString(bytes,offset+topicLen,eventLen);
          offset += topicLen + eventLen + metaLen;
          if (!IsChannelTopic(topic)) return result;
          result.Topic = topic;
          result.Signal = RoomSignal.Joined;
          if (encoding == 1 && offset < bytes.Length) {
            string json = Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
            if(binaryEvent=="message_deleted"||binaryEvent=="mesaj_sil"||binaryEvent=="delete_message")
              json="{\"event\":\""+binaryEvent+"\",\"payload\":"+json+"}";
            ParseJsonObjects(json, result.Rows, result.MediaJobs);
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
      ParseJsonObjects(fallback, result.Rows, result.MediaJobs);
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
        Collect(payload, result.Rows, result.MediaJobs, 0);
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
          Collect(obj, result.Rows, result.MediaJobs, 0);
        }
      } else {
        Collect(obj, result.Rows, result.MediaJobs, 0);
      }
    }
    return result;
  }

  internal static List<object> Parse(string content) {
    var list = new List<object>();
    ParseJsonObjects(content, list, null);
    return list;
  }
 }

 public class RoomWindow : Window {
  static readonly string BridgeScript = @"
(()=>{
  if(!/(^|\.)lumni\.live$/i.test(location.hostname))return;
  try{
    Object.defineProperty(document,'hidden',{get:()=>false,configurable:true});
    Object.defineProperty(document,'visibilityState',{get:()=>'visible',configurable:true});
    document.addEventListener('visibilitychange',e=>{if(e.isTrusted)e.stopImmediatePropagation();},true);
  }catch{}
  const ANON_KEY='sb_publishable_iWzdHfZp79npV3FFC2zxnV_ryLe1pZW';
  let gifCfg=null;
  const inflight=new Set();
  function getToken(){
    for(const store of [localStorage,sessionStorage]){
      try{
        for(let i=0;i<store.length;i++){
          const k=store.key(i);
          if(k&&k.endsWith('-auth-token')){
            const p=JSON.parse(store.getItem(k)||'null');
            const t=p&&(p.access_token||(p.currentSession&&p.currentSession.access_token));
            if(typeof t==='string'&&t.length>10)return t;
          }
        }
      }catch{}
    }
    return null;
  }
  async function getGifKey(){
    if(gifCfg)return gifCfg;
    const r=await fetch('/api/gif-ayari');
    if(!r.ok)return null;
    const j=await r.json();
    if(j&&j.kaynak==='klipy'&&typeof j.anahtar==='string'&&j.anahtar){gifCfg=j.anahtar;return gifCfg;}
    return null;
  }
  function blobToBase64(blob){
    return new Promise((res,rej)=>{
      const fr=new FileReader();
      fr.onload=()=>{const s=String(fr.result||'');const i=s.indexOf(',');res(i>=0?s.slice(i+1):'');};
      fr.onerror=rej;
      fr.readAsDataURL(blob);
    });
  }
  window.__ortakResolveMedia=async function(msgId,mediaId,mediaTur){
    const key=msgId+':'+mediaId;
    if(inflight.has(key))return;
    inflight.add(key);
    let sentOk=false;
    try{
      const token=getToken();
      if(mediaTur==='klipy'){
        const headers={'Content-Type':'application/json','apikey':ANON_KEY};
        if(token)headers['Authorization']='Bearer '+token;
        const r=await fetch('https://api.lumni.live/rest/v1/rpc/sohbet_gif_ac',{method:'POST',headers,body:JSON.stringify({p_ids:[Number(mediaId)]})});
        if(!r.ok)return;
        const rows=await r.json();
        const item=Array.isArray(rows)?rows.find(x=>String(x.id)===String(mediaId)):null;
        if(!item||item.kaynak!=='klipy'||!item.kimlik)return;
        const gk=await getGifKey();
        if(!gk)return;
        const kr=await fetch('https://api.klipy.com/api/v1/'+encodeURIComponent(gk)+'/gifs/items?ids='+encodeURIComponent(item.kimlik));
        if(!kr.ok)return;
        const kj=await kr.json();
        const gd=kj&&kj.data&&Array.isArray(kj.data.data)?kj.data.data[0]:null;
        const f=gd&&gd.file;
        const url=(f&&f.sm&&f.sm.gif&&f.sm.gif.url)||(f&&f.md&&f.md.gif&&f.md.gif.url)||(f&&f.hd&&f.hd.gif&&f.hd.gif.url)||(f&&f.md&&f.md.webp&&f.md.webp.url)||(f&&f.sm&&f.sm.webp&&f.sm.webp.url)||'';
        if(url&&/^https:\/\//i.test(url)){
          sentOk=true;
          window.chrome.webview.postMessage(JSON.stringify({kind:'media-url',id:String(msgId),mediaKind:'gif',url}));
        }
        return;
      }
      if(!token)return;
      const r=await fetch('/api/sohbet-medya/'+encodeURIComponent(String(mediaId)),{headers:{Authorization:'Bearer '+token}});
      if(!r.ok)return;
      const blob=await r.blob();
      if(!blob||blob.size===0||blob.size>6*1024*1024)return;
      const mime=(blob.type||r.headers.get('content-type')||'image/jpeg').split(';')[0].trim().toLowerCase();
      if(!/^image\/(gif|jpeg|png|webp)$/.test(mime))return;
      const b64=await blobToBase64(blob);
      if(!b64)return;
      sentOk=true;
      window.chrome.webview.postMessage(JSON.stringify({
        kind:'media-blob',id:String(msgId),mediaKey:'lumni-'+String(mediaId).replace(/[^a-zA-Z0-9_-]/g,''),
        mediaKind:mediaTur==='gif'||mime==='image/gif'?'gif':'image',mime,data:b64
      }));
    }catch{}finally{
      inflight.delete(key);
      if(!sentOk){try{window.chrome.webview.postMessage(JSON.stringify({kind:'media-fail',id:String(msgId),mediaKind:mediaTur==='gif'||mediaTur==='klipy'?'gif':'image'}));}catch{}}
    }
  };
})();
";

  readonly MainWindow controller;
  readonly WebView2 view = new WebView2();
  readonly JavaScriptSerializer js = new JavaScriptSerializer { RecursionLimit = 12, MaxJsonLength = 10 * 1024 * 1024 };
  readonly Dictionary<string, HashSet<string>> activeChannels = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
  readonly HashSet<string> pendingLeaveRefs = new HashSet<string>(StringComparer.Ordinal);
  CoreWebView2DevToolsProtocolEventReceiver wsRecv, wsSent, wsClosed, httpRecv;
  bool released, hasMessages, hasHistoryLoad;
  string lastSentState = "off";

  internal async Task<string> SendChatAsync(string text) {
    if(released||view.CoreWebView2==null||(lastSentState!="live"&&lastSentState!="room")||view.Source?.Host!="app.lumni.live")return "room";
    string url=view.Source.AbsoluteUri;
    string script;
    using(var reader=new System.IO.StreamReader(typeof(RoomWindow).Assembly.GetManifestResourceStream("LumniComposer.js")))
      script=reader.ReadToEnd();
    async Task<string> Run(string phase){
      var code="("+script+"\n)("+js.Serialize(text)+","+js.Serialize(phase)+","+js.Serialize(url)+")";
      return js.Deserialize<string>(await view.CoreWebView2.ExecuteScriptAsync(code));
    }
    var result=await Run("fill");
    if(result!="ready")return result;
    // React creates the chat-send button only once the field has text.
    for(int i=0;i<12;i++){
      await Task.Delay(100);
      if(released||(lastSentState!="live"&&lastSentState!="room")||view.Source?.AbsoluteUri!=url)return "room";
      result=await Run("send");
      if(result!="waiting")return result;
    }
    return "waiting";
  }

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

  int pinVersion;
  async void OnPinResponse(object sender, CoreWebView2WebResourceResponseReceivedEventArgs e) {
    try {
      if (released || !IsLumniHost(view.Source) ||
          !Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) ||
          uri.Scheme != "https" || !uri.AbsolutePath.EndsWith("/rpc/kanal_sabit_mesaji", StringComparison.Ordinal) ||
          !(IsLumniHost(uri) || uri.Host.EndsWith(".supabase.co", StringComparison.OrdinalIgnoreCase)) ||
          e.Request.Method != "POST" || e.Response.StatusCode != 200) return;
      var version = ++pinVersion;
      using (var body = await e.Response.GetContentAsync()) {
        if (body == null || released || version != pinVersion) return;
        using (var reader = new StreamReader(body, Encoding.UTF8)) {
          var chars = new char[32769];
          int n = await reader.ReadBlockAsync(chars, 0, chars.Length);
          if (released || version != pinVersion || n >= chars.Length || !IsLumniHost(view.Source)) return;
          if (RoomMessages.TryPin(new string(chars, 0, n), out var row))
            controller.Send(new { type = "lumni-pin", row });
        }
      }
    } catch (IOException) { } catch (InvalidOperationException) { } catch (System.Runtime.InteropServices.COMException) { }
      catch (ArgumentException) { } catch (NotSupportedException) { } catch (OperationCanceledException) { }
  }

  void ResetRoomTracking() {
    pinVersion++;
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
      if (next == "open") pinVersion++;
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
      web.Settings.IsWebMessageEnabled = true;
      web.Settings.IsPasswordAutosaveEnabled = false;
      web.Settings.IsGeneralAutofillEnabled = false;
      web.IsMuted = true;
      web.WebMessageReceived += OnWebMessage;
      web.WebResourceResponseReceived += OnPinResponse;
      web.NewWindowRequested += (s, e) => {
        e.Handled = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && IsAllowedAuthHost(u)) web.Navigate(e.Uri);
      };
      web.NavigationStarting += (s, e) => { ResetRoomTracking(); };
      await web.AddScriptToExecuteOnDocumentCreatedAsync(BridgeScript);
      using(var reader=new System.IO.StreamReader(typeof(RoomWindow).Assembly.GetManifestResourceStream("LumniBadges.js")))
        await web.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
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

  void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e) {
    if (released || !IsLumniHost(view.Source)) return;
    try {
      var raw = e.TryGetWebMessageAsString();
      if (string.IsNullOrEmpty(raw) || raw.Length > 9 * 1024 * 1024) return;
      var msg = js.Deserialize<Dictionary<string, object>>(raw);
      if (msg == null || !msg.TryGetValue("kind", out var kObj) || !(kObj is string kind)) return;

      if(kind=="room-badges"){
        if(view.Source.Host=="app.lumni.live"&&Uri.TryCreate(e.Source,UriKind.Absolute,out var senderUri)&&
           senderUri.Host=="app.lumni.live"&&senderUri.Scheme=="https"&&msg.TryGetValue("ids",out var ids)&&ids is IList list)
          controller.Send(new{type="lumni-badges",ids=list.OfType<string>().Where(id=>id.Length>0&&id.Length<=256).Take(100).ToArray()});
        return;
      }
      if (kind == "media-url") {
        var id = msg.TryGetValue("id", out var iObj) ? iObj as string ?? "" : "";
        var url = msg.TryGetValue("url", out var uObj) ? uObj as string ?? "" : "";
        var mediaKind = msg.TryGetValue("mediaKind", out var mkObj) ? mkObj as string ?? "gif" : "gif";
        if (id.Length > 0 && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
          controller.Send(new { type = "media", id, media = url, mediaKind });
        }
      } else if (kind == "media-fail") {
        var id = msg.TryGetValue("id", out var iObj) ? iObj as string ?? "" : "";
        var mediaKind = msg.TryGetValue("mediaKind", out var mkObj) ? mkObj as string ?? "image" : "image";
        if (id.Length > 0) controller.Send(new { type = "media-fail", id, mediaKind });
      } else if (kind == "media-blob") {
        var id = msg.TryGetValue("id", out var iObj) ? iObj as string ?? "" : "";
        var mediaKey = msg.TryGetValue("mediaKey", out var keyObj) ? keyObj as string ?? "" : "";
        var mediaKind = msg.TryGetValue("mediaKind", out var mkObj) ? mkObj as string ?? "image" : "image";
        var mime = msg.TryGetValue("mime", out var mObj) ? mObj as string ?? "image/jpeg" : "image/jpeg";
        var b64 = msg.TryGetValue("data", out var dObj) ? dObj as string ?? "" : "";
        var tok = controller.MediaToken;
        if (id.Length > 0 && mediaKey.Length > 0 && b64.Length > 0 && !string.IsNullOrEmpty(tok)) {
          Task.Run(async () => {
            try {
              var bytes = Convert.FromBase64String(b64);
              await MediaLoader.UploadInternalMediaAsync(tok, mediaKey, id, mediaKind, mime, bytes).ConfigureAwait(false);
            } catch { }
          });
        }
      }
    } catch { }
  }

  async void TriggerMediaJobs(List<MediaJob> jobs) {
    if (released || jobs == null || jobs.Count == 0 || view.CoreWebView2 == null) return;
    foreach (var job in jobs) {
      try {
        var script = "window.__ortakResolveMedia&&window.__ortakResolveMedia(" +
                     js.Serialize(job.MsgId) + "," + js.Serialize(job.MediaId) + "," + js.Serialize(job.MediaTur) + ");";
        await view.CoreWebView2.ExecuteScriptAsync(script);
      } catch { }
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
        controller.Send(new { type = "lumni", channel = frame.Topic, rows = frame.Rows });
        if (frame.MediaJobs.Count > 0) TriggerMediaJobs(frame.MediaJobs);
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
    try { if (view.CoreWebView2 != null) view.CoreWebView2.WebResourceResponseReceived -= OnPinResponse; } catch { }
    if (wsRecv != null) wsRecv.DevToolsProtocolEventReceived -= OnWsReceived;
    if (wsSent != null) wsSent.DevToolsProtocolEventReceived -= OnWsSent;
    if (wsClosed != null) wsClosed.DevToolsProtocolEventReceived -= OnWsClosed;
    if (httpRecv != null) httpRecv.DevToolsProtocolEventReceived -= OnHttpReceived;
    try { if (view.CoreWebView2 != null) view.CoreWebView2.WebMessageReceived -= OnWebMessage; } catch { }
    try { view.Dispose(); } catch { }
    try { Close(); } catch { }
  }
 }
}
