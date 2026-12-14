package app.ortakchat.mobile;
import android.app.*;
import android.content.*;
import android.os.*;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.text.*;
import android.view.*;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.webkit.*;
import android.widget.*;
import java.io.*;
import java.net.*;
import java.util.*;
import org.json.*;

public final class MainActivity extends Activity {
    private static final int BG=0xff0d111a, PANEL=0xff192130, INK=0xffeef4ff, MUTE=0xffafbdd1, MINT=0xff86f5cd, LILAC=0xffcdadff;
    private static final String SITE="https://github.com/bylordwz/ortak-chat/releases/latest";
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final ArrayList<JSONObject> rows=new ArrayList<>();
    private final String[] styles={"Gece","Neon","Kâğıt","Terminal","Şeker","Sade"};
    private LinearLayout root,stream;
    private ScrollView scroll;
    private TextView status;
    private EditText code;
    private Button release,connect,theme;
    private int selected=0,source=0;
    private volatile ChatLink link;
    private boolean waiting,online;
    private String retryCode;
    private int attempts;
    private WebView web;
    private LinearLayout content;
    private final Runnable retry=new Runnable(){public void run(){if(retryCode!=null&&link==null)join(retryCode);}};
    private final Runnable updates=new Runnable(){public void run(){checkRelease();ui.postDelayed(this,21600000);}};
    private final Runnable expire=new Runnable(){public void run(){render();}};
    private int px(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
    private GradientDrawable round(int color,int radius){
        GradientDrawable d=new GradientDrawable();d.setCornerRadius(px(radius));d.setColor(color);return d;
    }
    private LinearLayout layout(boolean row){
        LinearLayout l=new LinearLayout(this);l.setOrientation(row?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        if(row)l.setGravity(Gravity.CENTER_VERTICAL);
        return l;
    }
    private LinearLayout.LayoutParams weight(){return new LinearLayout.LayoutParams(0,-2,1);}
    private TextView label(String s,int size,int color,boolean bold){
        TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(color);
        if(bold)t.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        t.setLineSpacing(px(2),1);return t;
    }
    private Button button(String title,boolean primary,View.OnClickListener action){
        Button b=new Button(this);b.setText(title);b.setAllCaps(false);b.setTextSize(13);
        b.setTypeface(Typeface.DEFAULT,Typeface.BOLD);b.setTextColor(primary?0xff072820:INK);
        b.setBackground(round(primary?MINT:PANEL,12));b.setPadding(px(10),px(8),px(10),px(8));
        b.setMinimumWidth(0);b.setMinWidth(0);b.setMinHeight(px(43));b.setMinimumHeight(px(43));
        b.setOnClickListener(action);return b;
    }
    private void gap(LinearLayout p,int size){p.addView(new Space(this),px(size),px(size));}
    protected void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        getWindow().setStatusBarColor(BG);getWindow().setNavigationBarColor(BG);
        root=layout(false);root.setBackgroundColor(BG);
        root.setOnApplyWindowInsetsListener((v,i)->{
            int top=i.getSystemWindowInsetTop(),bottom=i.getSystemWindowInsetBottom();
            v.setPadding(px(15)+i.getSystemWindowInsetLeft(),top+px(10),px(15)+i.getSystemWindowInsetRight(),bottom+px(8));
            return i.consumeSystemWindowInsets();
        });
        setContentView(root);
        LinearLayout title=layout(true);
        title.addView(label("Ortak Chat",24,INK,true),weight());
        release=button("2.2.0",false,v->openRelease());
        title.addView(release);root.addView(title);gap(root,12);
        content=layout(false);root.addView(content,new LinearLayout.LayoutParams(-1,0,1));
        status=label("Android  •  Aynı ağdaki bilgisayara bağlan",13,MUTE,false);
        content.addView(status);gap(content,10);
        LinearLayout row=layout(true);
        code=new EditText(this);
        code.setHint("PC’deki bağlantı kodu");code.setHintTextColor(MUTE);code.setSingleLine();
        code.setTextSize(15);code.setTextColor(INK);code.setPadding(px(12),px(12),px(10),px(12));
        code.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        code.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        code.setSaveEnabled(false);code.setBackground(round(PANEL,12));code.setImeOptions(EditorInfo.IME_ACTION_DONE|EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        code.setFilters(new InputFilter[]{new InputFilter.LengthFilter(50)});
        row.addView(code,weight());gap(row,8);
        connect=button("Bağlan",true,v->toggle());
        row.addView(connect);content.addView(row);
        code.setOnEditorActionListener((v,id,e)->{if(id==EditorInfo.IME_ACTION_DONE){toggle();return true;}return false;});
        gap(content,10);
        LinearLayout filter=layout(true);
        Button sources=button("Tümü ▾",false,v->{
            String[] choices={"Tümü","Lumni","TikTok"};
            new AlertDialog.Builder(this).setTitle("Sohbet kaynağı").setItems(choices,(d,n)->{
                source=n;((Button)v).setText(choices[n]+" ▾");render();
            }).show();
        });
        theme=button("Gece ▾",false,v->new AlertDialog.Builder(this).setTitle("Tema").setItems(styles,(d,n)->{
            selected=n;theme.setText(styles[n]+" ▾");render();
        }).show());
        filter.addView(sources,weight());gap(filter,8);filter.addView(theme,weight());gap(filter,8);
        filter.addView(button("Temizle",false,v->{rows.clear();render();}),weight());content.addView(filter);gap(content,10);
        scroll=new ScrollView(this);scroll.setFillViewport(true);stream=layout(false);
        scroll.addView(stream,new ScrollView.LayoutParams(-1,-2));content.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        gap(content,10);
        LinearLayout live=layout(true);
        live.addView(button("Lumni’yi aç ↗",false,v->platform("https://app.lumni.live/")),weight());gap(live,8);
        live.addView(button("TikTok LIVE ↗",false,v->platform("https://www.tiktok.com/live")),weight());content.addView(live);
        render();
    }
    private void toggle(){
        if(link!=null||retryCode!=null){stop();status.setText("Bağlantı kesildi");rows.clear();render();return;}
        String data=code.getText().toString();
        try{ChatLink.unpack(data);}catch(Exception e){status.setText("PC’deki 32 karakterli kodu kontrol et.");return;}
        ((InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(code.getWindowToken(),0);
        attempts=0;retryCode=data;join(data);
    }
    private void stop(){
        ui.removeCallbacks(retry);retryCode=null;
        ChatLink old=link;link=null;if(old!=null)old.close();
        waiting=online=false;connect.setText("Bağlan");code.setEnabled(true);code.setHint("PC’deki bağlantı kodu");
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }
    private void join(String data){
        if(link!=null)return;
        ChatLink c=new ChatLink();link=c;connect.setText("Ayır");code.setEnabled(false);
        status.setText("Bağlanıyor…");waiting=true;
        new Thread(()->{
            try{
                c.open(data);
                while(c==link){
                    JSONObject obj=new JSONObject(c.read());
                    if(!"ping".equals(obj.optString("type")))ui.post(()->{if(link==c)receive(obj);});
                }
            }catch(Exception ignored){}finally{
                c.close();
                ui.post(()->{
                    if(link!=c)return;
                    link=null;
                    if((online||attempts>0)&&attempts<4&&retryCode!=null){
                        attempts++;status.setText("Ağ kesildi. Yeniden bağlanıyor…");ui.postDelayed(retry,2000L*attempts);
                    }else{stop();status.setText("Bağlanamadı. Kodu, Wi-Fi ağını ve PC’yi kontrol et.");}
                });
            }
        },"chat").start();
    }
    private void receive(JSONObject obj){
        String t=obj.optString("type");
        if(t.equals("init")){
            online=true;attempts=0;waiting=false;status.setText("●  Canlı  ·  Şifreli yerel bağlantı");
            code.setText("");code.setHint("Bilgisayar bağlı");
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        }
        if(t.equals("clear")||t.equals("reset")||t.equals("init"))rows.clear();
        if(t.equals("rows")||t.equals("reset")||t.equals("init")){
            JSONArray list=obj.optJSONArray(t.equals("init")?"rows":"value");
            if(list!=null)for(int i=0;i<list.length();i++)if(list.optJSONObject(i)!=null)rows.add(list.optJSONObject(i));
        }
        while(rows.size()>50)rows.remove(0);
        if(!t.equals("style"))render();
    }
    private void render(){
        ui.removeCallbacks(expire);
        long now=System.currentTimeMillis(),next=Long.MAX_VALUE;
        stream.removeAllViews();
        stream.setGravity(rows.isEmpty()?Gravity.CENTER:Gravity.BOTTOM);
        for(JSONObject row:rows){
            boolean tt="tiktok".equals(row.optString("platform"));
            if((source==1&&tt)||(source==2&&!tt))continue;
            if("test".equals(row.optString("kind"))){
                long rest=row.optLong("ts")+8000-now;if(rest<=0)continue;next=Math.min(next,rest);
            }
            int accent=tt?MINT:LILAC;
            int bg=new int[]{PANEL,0xff251548,0xfffff8e9,0xff0c221b,tt?0xffd7f5ff:0xffffdfed,0xff101622}[selected];
            boolean light=selected==2||selected==4;
            LinearLayout card=layout(false);
            card.setBackground(round(bg,selected==3?3:13));card.setPadding(px(13),px(9),px(13),px(10));
            String prefix=tt?"TikTok":"Lumni";
            TextView owner=label(prefix+"  ·  "+row.optString("user"),14,light?(tt?0xff096856:0xff783683):selected==3?MINT:accent,true);
            card.addView(owner);
            TextView body=label(row.optString("text"),17,light?BG:INK,false);
            if(selected==3)body.setTypeface(Typeface.MONOSPACE);
            card.addView(body);stream.addView(card);gap(stream,7);
        }
        if(next!=Long.MAX_VALUE)ui.postDelayed(expire,next+15);
        if(stream.getChildCount()==0){
            stream.setGravity(Gravity.CENTER);
            TextView t=label(online?"Yeni mesajları bekliyorum":"Sohbetini cebine al",21,MINT,true);
            t.setGravity(Gravity.CENTER);stream.addView(t);gap(stream,10);
            TextView help=label(online?"PC’de yayın odanı veya TikTok kanalını aç.":"Bilgisayarda Ortak Chat → Telefon → Kod oluştur yolunu izle. İki cihaz aynı özel ağda olmalı.\n\nPC olmadan aşağıdaki düğmelerle platformların kendi yayın sayfalarını açabilirsin.",15,MUTE,false);
            help.setGravity(Gravity.CENTER);help.setPadding(px(12),0,px(12),0);stream.addView(help);
        }
        scroll.post(()->scroll.fullScroll(View.FOCUS_DOWN));
    }
    private void platform(String url){
        if(web!=null)return;
        content.setVisibility(View.GONE);
        LinearLayout frame=layout(false);
        frame.addView(button("‹  Sohbete dön",true,v->hideSite()));
        web=new WebView(this);
        WebSettings options=web.getSettings();options.setJavaScriptEnabled(true);options.setDomStorageEnabled(true);
        options.setAllowContentAccess(false);options.setAllowFileAccess(false);options.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        options.setMediaPlaybackRequiresUserGesture(true);
        android.webkit.CookieManager.getInstance().setAcceptThirdPartyCookies(web,false);
        web.setWebViewClient(new WebViewClient(){
          public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest r){
            Uri u=r.getUrl();String h=u.getHost();
            return !"https".equals(u.getScheme())||h==null||!(h.equals("app.lumni.live")||h.equals("lumni.live")||h.equals("tiktok.com")||h.endsWith(".tiktok.com"));
          }
        });
        frame.addView(web,new LinearLayout.LayoutParams(-1,0,1));
        root.addView(frame,new LinearLayout.LayoutParams(-1,0,1));
        web.loadUrl(url);
    }
    private void hideSite(){
        if(web==null)return;
        ViewGroup frame=(ViewGroup)web.getParent();frame.removeView(web);root.removeView(frame);
        web.stopLoading();web.destroy();web=null;content.setVisibility(View.VISIBLE);
    }
    @Override public void onBackPressed(){if(web!=null)hideSite();else super.onBackPressed();}
    private void openRelease(){
        try{startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse(SITE)));}
        catch(Exception e){Toast.makeText(this,"Tarayıcı açılamadı",Toast.LENGTH_LONG).show();}
    }
    private void checkRelease(){
        new Thread(()->{
            HttpURLConnection conn=null;
            try{
                conn=(HttpURLConnection)new URL("https://api.github.com/repos/bylordwz/ortak-chat/releases/latest").openConnection();
                conn.setConnectTimeout(7000);conn.setReadTimeout(7000);conn.setInstanceFollowRedirects(false);
                conn.setRequestProperty("User-Agent","OrtakChat-Android");
                if(conn.getResponseCode()!=200)return;
                try(BufferedReader r=new BufferedReader(new InputStreamReader(conn.getInputStream(),"UTF-8"))){
                    StringBuilder text=new StringBuilder();String line;
                    while((line=r.readLine())!=null&&text.length()<524288)text.append(line);
                    String tag=new JSONObject(text.toString()).optString("tag_name");
                    if(!tag.matches("v?\\d+\\.\\d+\\.\\d+"))return;
                    String[] parts=tag.replace("v","").split("\\.");
                    String[] installed=getPackageManager().getPackageInfo(getPackageName(),0).versionName.split("\\.");
                    for(int i=0;i<3;i++){
                        int a=Integer.parseInt(parts[i]),b=Integer.parseInt(installed[i]);
                        if(a==b)continue;
                        if(a>b)ui.post(()->{if(!isDestroyed()){release.setText("Güncelle ↗");release.setTextColor(MINT);}});
                        break;
                    }
                }
            }catch(Exception ignored){}finally{if(conn!=null)conn.disconnect();}
        },"version").start();
    }
    private long checked;
    protected void onStart(){super.onStart();if(checked==0||System.currentTimeMillis()-checked>=21600000){checked=System.currentTimeMillis();updates.run();}else ui.postDelayed(updates,Math.min(21600000,21600000-System.currentTimeMillis()+checked));}
    protected void onStop(){ui.removeCallbacks(updates);super.onStop();}
    protected void onDestroy(){stop();hideSite();ui.removeCallbacksAndMessages(null);super.onDestroy();}
}
