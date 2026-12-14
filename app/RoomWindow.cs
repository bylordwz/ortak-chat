using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace OrtakChat {
 // Only public room comments and gifts go to the local renderer.
 internal static class RoomMessages {
  static string Value(Dictionary<string,object> d,string key){
    return d.TryGetValue(key,out var v) && (v is string||v is int||v is long||v is decimal)?v.ToString():"";
  }
  static string Limit(string s,int n)=>s.Length<=n?s:s.Substring(0,n);
  static void Collect(object obj,List<object> output,int depth){
    if(depth>10||obj==null||output.Count>=50)return;
    if(obj is Dictionary<string,object> d){
      if(d.ContainsKey("recipient_id")||d.ContainsKey("receiver_id")||d.ContainsKey("private_message")||d.ContainsKey("conversation_id")||d.ContainsKey("is_private")&&Equals(d["is_private"],true))return;
      var name=Value(d,"display_name");var type=Value(d,"type");
      if(type=="")type=Value(d,"kind");
      if(name.Length!=0){
        string kind="chat",text=Value(d,"content");
        if(type=="gift"||type=="yumurta_verildi"){
          kind="gift";var label=Value(d,"gift");var count=Value(d,"adet");
          text="🎁 "+(label!=""?label:type=="yumurta_verildi"?"Yumurta":"İkram")+(count!=""&&count!="1"?" ×"+count:"");
        }else if(type!=""&&type!="message"&&type!="chat")return;
        if(string.IsNullOrWhiteSpace(text))return;
        var avatar=Value(d,"avatar_url");if(avatar.Length==0)avatar=Value(d,"avatar");
        int.TryParse(Value(d,"level"),out var level);
        var role=Value(d,"role");var id=Value(d,"id");
        if(id.Length==0 && Value(d,"created_at")!="")id=Value(d,"created_at")+name+text;
        output.Add(new{kind,id=Limit(id,256),text=Limit(text,500),user=Limit(name,50),level,avatar=Limit(avatar,1499),mod=role=="5"||role=="10"});
        return;
      }
      foreach (var key in new[]{"payload","data","record","new","message","events","event","messages","records","row","value"}) {
        if(d.TryGetValue(key,out var item))Collect(item,output,depth+1);
      }
    }else if(obj is IList list)foreach(var item in list)Collect(item,output,depth+1);
  }
  internal static List<object> Parse(string content){
    var list=new List<object>();
    if(string.IsNullOrEmpty(content)||content.Length>262144||content.IndexOf("\"display_name\"",StringComparison.Ordinal)<0)return list;
    int begin=content.IndexOfAny(new[]{'{','['});
    if(begin<0)return list;
    try{
      var reader=new JavaScriptSerializer{RecursionLimit=32,MaxJsonLength=262144};
      Collect(reader.DeserializeObject(content.Substring(begin)),list,0);
    }catch(ArgumentException){}catch(InvalidOperationException){}
    return list;
  }
 }
 public class RoomWindow : Window {
  readonly MainWindow controller;
  readonly WebView2 view=new WebView2();
  CoreWebView2DevToolsProtocolEventReceiver receiver;
  bool released,hasMessages;
  public RoomWindow(MainWindow main){
    controller=main;Width=940;Height=690;
    Title="Lumni  ·  Kendi yayın odanı aç  —  Pencereyi kapatınca sohbet bağlantısı sürer";
    WindowStartupLocation=WindowStartupLocation.CenterScreen;
    Content=view;
    SourceInitialized+=(s,e)=>{if(!ScreenGuard.Protect(this))controller.ShowPrivacy(false);};
    Closing+=(s,e)=>{if(!released){e.Cancel=true;Hide();PausePreview();}};
    StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)PausePreview();};
  }
  async void PausePreview(){
    try{
      if(!released && view.Source?.Host=="app.lumni.live" && view.CoreWebView2!=null)
        await view.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(media=>media.pause())");
    }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
  }
  public async void Begin(){
    try{
      var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(MainWindow.Folder,"Lumni"));
      if(released)return;
      var opts=env.CreateCoreWebView2ControllerOptions();
      opts.IsInPrivateModeEnabled=true;
      await view.EnsureCoreWebView2Async(env,opts);
      if(released)return;
      var web=view.CoreWebView2;
      web.Settings.IsWebMessageEnabled=false;
      web.NewWindowRequested+=(s,e)=>e.Handled=true;
      web.Settings.IsPasswordAutosaveEnabled=false;
      web.Settings.IsGeneralAutofillEnabled=false;
      web.IsMuted=true;
      web.NavigationStarting+=(s,e)=>{hasMessages=false;controller.Send(new{type="room",value="open"});};
      await web.CallDevToolsProtocolMethodAsync("Network.enable","{\"maxTotalBufferSize\":1048576,\"maxResourceBufferSize\":65536}");
      if(released)return;
      receiver=web.GetDevToolsProtocolEventReceiver("Network.webSocketFrameReceived");
      receiver.DevToolsProtocolEventReceived+=OnComment;
      web.Navigate("https://app.lumni.live/");
    }catch(Exception){
      if(!released) {
        MessageBox.Show(controller,"Lumni penceresi açılamadı. Microsoft Edge WebView2 Runtime kurulumunu ve internet bağlantını kontrol et.","Lumni");
        Hide();
      }
    }
  }
  void OnComment(object sender,CoreWebView2DevToolsProtocolEventReceivedEventArgs e){
    if(released||view.Source==null||view.Source.Scheme!="https"||view.Source.Host!="app.lumni.live")return;
    try{
      var wrapper=e.ParameterObjectAsJson;
      if(wrapper.Length>400000||(!wrapper.Contains("display_name")&&!wrapper.Contains("\"opcode\":2")))return;
      var j=new JavaScriptSerializer{RecursionLimit=12};
      var data=j.Deserialize<Dictionary<string,object>>(wrapper);
      if(!(data["response"] is Dictionary<string,object> response)||!(response["payloadData"] is string raw))return;
      if(Convert.ToInt32(response["opcode"])==2)raw=Encoding.UTF8.GetString(Convert.FromBase64String(raw));
      var rows=RoomMessages.Parse(raw);
      if(rows.Count==0)return;
      if(!hasMessages){hasMessages=true;controller.Send(new{type="room",value="live"});}
      controller.Send(new{type="lumni",rows});
    }catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}catch(KeyNotFoundException){}
  }
  public void Release(){
    released=true;
    if(receiver!=null)receiver.DevToolsProtocolEventReceived-=OnComment;
    view.Dispose();Close();
  }
 }
}
