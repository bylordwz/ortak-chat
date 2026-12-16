package app.ortakchat.mobile;
import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.hardware.camera2.*;
import android.hardware.camera2.params.StreamConfigurationMap;
import android.media.Image;
import android.media.ImageReader;
import android.os.*;
import android.graphics.Color;
import android.graphics.ImageFormat;
import android.graphics.Matrix;
import android.graphics.SurfaceTexture;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.text.*;
import android.text.style.BackgroundColorSpan;
import android.text.style.ForegroundColorSpan;
import android.text.style.StyleSpan;
import android.util.Size;
import android.view.*;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.*;
import java.io.*;
import java.net.*;
import java.nio.ByteBuffer;
import java.util.*;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.regex.*;
import org.json.*;

public final class MainActivity extends Activity {
    private static final int BG=0xff0d111a, PANEL=0xff192130, INK=0xffeef4ff, MUTE=0xffafbdd1, MINT=0xff86f5cd, LILAC=0xffcdadff, KICK_GREEN=0xff53fc18, YT_RED=0xffff6b6b, TW_PURPLE=0xffb983ff;
    private static final Pattern MENTION_RX=Pattern.compile("(^|[\\s(\\[\"',:;])(@[A-Za-z0-9_.\u00C0-\u024F\u0400-\u04FF-]+)");
    private static final String SITE="https://github.com/bylordwz/ortak-chat/releases/latest";
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final ArrayList<JSONObject> rows=new ArrayList<>();
    private final String[] styles={"Gece","Neon","Kâğıt","Terminal","Şeker","Sade","Kor","Buz","Retro","Altın","Orman","Gündüz"};
    private LinearLayout root,stream;
    private ScrollView scroll;
    private TextView status;
    private EditText code;
    private Button release,connect,theme,scan;
    private int selected=0,source=0;
    private volatile ChatLink link;
    private boolean online,active,scheduled;
    private String retryCode;
    private int attempts;
    private LinearLayout content;
    private final Runnable retry=new Runnable(){public void run(){if(retryCode!=null&&link==null)join(retryCode);}};
    private final Runnable updates=new Runnable(){public void run(){checked=SystemClock.elapsedRealtime();checkRelease();ui.postDelayed(this,21600000);}};
    private final Runnable expire=new Runnable(){public void run(){render();}};
    private final Runnable refresh=()->{scheduled=false;if(active)render();};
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
        String ver="2.6.0";
        try{ver=getPackageManager().getPackageInfo(getPackageName(),0).versionName;}catch(Exception ignored){}
        release=button(ver,false,v->openRelease());
        title.addView(release);root.addView(title);gap(root,12);
        content=layout(false);root.addView(content,new LinearLayout.LayoutParams(-1,0,1));
        status=label("PC sohbeti  •  Bağlantı bekleniyor",13,MUTE,false);
        content.addView(status);gap(content,10);
        LinearLayout row=layout(true);
        code=new EditText(this);
        code.setHint("PC’deki bağlantı kodu");code.setHintTextColor(MUTE);code.setSingleLine();
        code.setTextSize(15);code.setTextColor(INK);code.setPadding(px(12),px(12),px(10),px(12));
        code.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        code.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        code.setSaveEnabled(false);code.setBackground(round(PANEL,12));code.setImeOptions(EditorInfo.IME_ACTION_DONE|EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        code.setFilters(new InputFilter[]{new InputFilter.LengthFilter(50)});
        row.addView(code,weight());gap(row,6);
        scan=button("QR",false,v->startQrScan());
        row.addView(scan);gap(row,6);
        connect=button("Bağlan",true,v->toggle());
        row.addView(connect);content.addView(row);
        code.setOnEditorActionListener((v,id,e)->{if(id==EditorInfo.IME_ACTION_DONE){toggle();return true;}return false;});
        gap(content,10);
        LinearLayout filter=layout(true);
        Button sources=button("Tümü ▾",false,v->{
            String[] choices={"Tümü","Lumni","TikTok","Kick","YouTube","Twitch","@Etiketler","Hediyeler"};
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
        online=false;connect.setText("Bağlan");code.setEnabled(true);scan.setEnabled(true);code.setHint("PC’deki bağlantı kodu");
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }
    private void join(String data){
        if(link!=null)return;
        ChatLink c=new ChatLink();link=c;connect.setText("Ayır");code.setEnabled(false);scan.setEnabled(false);
        status.setText("Bağlanıyor…");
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
                    }else{stop();rows.clear();render();status.setText("Bağlanamadı. Kodu, Wi-Fi ağını ve PC’yi kontrol et.");}
                });
            }
        },"chat").start();
    }
    private void receive(JSONObject obj){
        String t=obj.optString("type");
        if(t.equals("init")){
            online=true;attempts=0;status.setText("●  Canlı  ·  Şifreli yerel bağlantı");
            code.setText("");code.setHint("Bilgisayar bağlı");
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        }
        if(t.equals("clear")||t.equals("reset")||t.equals("init"))rows.clear();
        if(t.equals("rows")||t.equals("reset")||t.equals("init")){
            JSONArray list=obj.optJSONArray(t.equals("init")?"rows":"value");
            long localNow=System.currentTimeMillis();
            if(list!=null)for(int i=0;i<list.length();i++){
                JSONObject item=list.optJSONObject(i);
                if(item!=null){
                    if("test".equals(item.optString("kind"))&&!item.has("_localTs")){
                        try{item.put("_localTs",localNow);}catch(Exception ignored){}
                    }
                    rows.add(item);
                }
            }
        }
        while(rows.size()>50)rows.remove(0);
        if(t.equals("rows")){
            if(active&&!scheduled){scheduled=true;ui.postDelayed(refresh,180);}
        }else if(!t.equals("style")&&active)render();
    }
    private void render(){
        ui.removeCallbacks(expire);ui.removeCallbacks(refresh);scheduled=false;
        long now=System.currentTimeMillis(),next=Long.MAX_VALUE;
        stream.removeAllViews();
        stream.setGravity(rows.isEmpty()?Gravity.CENTER:Gravity.BOTTOM);
        for(JSONObject row:rows){
            String plat=row.optString("platform","lumni");
            boolean tt="tiktok".equals(plat),kk="kick".equals(plat),yt="youtube".equals(plat),tw="twitch".equals(plat);
            boolean gift="gift".equals(row.optString("kind"));
            String rawText=row.optString("text");
            if((source==1&&!"lumni".equals(plat))||(source==2&&!tt)||(source==3&&!kk)||(source==4&&!yt)||(source==5&&!tw)||(source==6&&!MENTION_RX.matcher(rawText).find())||(source==7&&!gift))continue;
            if("test".equals(row.optString("kind"))){
                long baseTs=row.has("_localTs")?row.optLong("_localTs"):row.optLong("ts");
                long rest=baseTs+8000-now;if(rest<=0)continue;next=Math.min(next,rest);
            }
            int accent=gift?0xffffc756:(tt?MINT:kk?KICK_GREEN:yt?YT_RED:tw?TW_PURPLE:LILAC);
            int sekerBg=tt?0xffd7f5ff:kk?0xffdefce2:yt?0xffffe3e3:tw?0xffede4ff:0xffffdfed;
            int bg=new int[]{PANEL,0xff251548,0xfffff8e9,0xff0c221b,sekerBg,0xff101622,0xff1a100d,0xff0e1b2b,0xff140f2d,0xff121110,0xff0d1f18,0xffffffff}[selected];
            boolean light=selected==2||selected==4||selected==11;
            LinearLayout card=layout(false);
            card.setBackground(round(bg,selected==3||selected==8?3:13));card.setPadding(px(13),px(9),px(13),px(10));
            String prefix=tt?"TikTok":kk?"Kick":yt?"YouTube":tw?"Twitch":"Lumni";
            String badge=(row.optBoolean("mod")?"MOD  ":"")+(row.optInt("level")>0?"★"+row.optInt("level")+"  ":"");
            int lightAccent=gift?0xff803900:tt?0xff096856:kk?0xff1d6b15:yt?0xffa82020:tw?0xff5b21b6:0xff783683;
            int ownerColor=light?lightAccent:selected==3?(gift?0xffffc756:kk?KICK_GREEN:yt?YT_RED:tw?TW_PURPLE:MINT):selected==6&&!gift&&!tt&&!kk&&!yt&&!tw?0xffffb085:selected==9&&!gift&&!tt&&!kk&&!yt&&!tw?0xfff3d078:accent;
            TextView owner=label(prefix+"  ·  "+badge+row.optString("user"),14,ownerColor,true);
            card.addView(owner);
            SpannableStringBuilder sb=new SpannableStringBuilder();
            JSONArray tags=row.optJSONArray("tags");
            int orangeFg=light?0xffc94a00:0xffffa94d;
            int orangeBg=light?0x33ff8c00:0x38ff922b;
            if(tags!=null)for(int ti=0;ti<tags.length();ti++){
                String tg=tags.optString(ti,"").trim();
                if(!tg.isEmpty()){
                    int s=sb.length();
                    sb.append(" ").append(tg).append(" ");
                    sb.setSpan(new ForegroundColorSpan(orangeFg),s,sb.length(),Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
                    sb.setSpan(new BackgroundColorSpan(orangeBg),s,sb.length(),Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
                    sb.setSpan(new StyleSpan(Typeface.BOLD),s,sb.length(),Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
                    sb.append(" ");
                }
            }
            int textStart=sb.length();
            sb.append(rawText);
            Matcher matcher=MENTION_RX.matcher(rawText);
            while(matcher.find()){
                int ms=textStart+matcher.start(2), me=textStart+matcher.end(2);
                sb.setSpan(new ForegroundColorSpan(orangeFg),ms,me,Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
                sb.setSpan(new BackgroundColorSpan(orangeBg),ms,me,Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
                sb.setSpan(new StyleSpan(Typeface.BOLD),ms,me,Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
            }
            TextView body=label("",17,light?BG:INK,false);
            body.setText(sb);
            if(selected==3)body.setTypeface(Typeface.MONOSPACE);
            card.addView(body);stream.addView(card);gap(stream,7);
        }
        if(next!=Long.MAX_VALUE)ui.postDelayed(expire,next+15);
        if(stream.getChildCount()==0){
            stream.setGravity(Gravity.CENTER);
            TextView t=label(online?"Yeni mesajları bekliyorum":"Bilgisayarını bağla",21,MINT,true);
            t.setGravity(Gravity.CENTER);stream.addView(t);gap(stream,10);
            TextView help=label(online?"PC’de yayın odanı veya TikTok, Kick, YouTube, Twitch kanalını aç.":"Bilgisayarda Ortak Chat → Telefon → Kod oluştur yolunu izle. İki cihaz aynı özel ağda olmalı.\n\nLumni, TikTok, Kick, YouTube ve Twitch mesajları bilgisayardan gelir. Kodunu paylaşma.",15,MUTE,false);
            help.setGravity(Gravity.CENTER);help.setPadding(px(12),0,px(12),0);stream.addView(help);
        }
        scroll.post(()->scroll.fullScroll(View.FOCUS_DOWN));
    }
    private void startQrScan(){
        if(link!=null||retryCode!=null)return;
        if(checkSelfPermission(android.Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED){
            requestPermissions(new String[]{android.Manifest.permission.CAMERA},4852);
            return;
        }
        openQrScanner();
    }
    public void onRequestPermissionsResult(int reqCode,String[] perms,int[] grants){
        super.onRequestPermissionsResult(reqCode,perms,grants);
        if(reqCode==4852){
            if(grants.length>0&&grants[0]==PackageManager.PERMISSION_GRANTED)openQrScanner();
            else status.setText("QR okutmak için kamera izni gerekli.");
        }
    }
    private Size pickCameraSize(Size[] choices,int targetW,int targetH){
        if(choices==null||choices.length==0)return new Size(targetW,targetH);
        Size best=choices[0];int bestDiff=Integer.MAX_VALUE;
        for(Size s:choices){
            if(s.getWidth()>1920||s.getHeight()>1080)continue;
            int diff=Math.abs(s.getWidth()-targetW)+Math.abs(s.getHeight()-targetH);
            if(diff<bestDiff){bestDiff=diff;best=s;}
        }
        return best;
    }
    private void openQrScanner(){
        Dialog dlg=new Dialog(this,android.R.style.Theme_Black_NoTitleBar_Fullscreen);
        if(dlg.getWindow()!=null)dlg.getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        FrameLayout box=new FrameLayout(this);box.setBackgroundColor(Color.BLACK);
        TextureView preview=new TextureView(this);
        box.addView(preview,new FrameLayout.LayoutParams(-1,-1));

        View reticle=new View(this);
        GradientDrawable rd=new GradientDrawable();
        rd.setColor(0);rd.setStroke(px(3),MINT);rd.setCornerRadius(px(16));
        reticle.setBackground(rd);
        FrameLayout.LayoutParams rlp=new FrameLayout.LayoutParams(px(230),px(230));
        rlp.gravity=Gravity.CENTER;
        box.addView(reticle,rlp);

        TextView tip=label("PC’deki QR kodu çerçeveye ortala",15,INK,true);
        tip.setGravity(Gravity.CENTER);tip.setPadding(px(16),px(14),px(16),px(14));
        tip.setBackgroundColor(0x99000000);
        FrameLayout.LayoutParams tlp=new FrameLayout.LayoutParams(-1,-2);tlp.gravity=Gravity.TOP;
        box.addView(tip,tlp);

        Button cancel=button("İptal",false,v->dlg.dismiss());
        FrameLayout.LayoutParams clp=new FrameLayout.LayoutParams(-2,-2);
        clp.gravity=Gravity.BOTTOM|Gravity.CENTER_HORIZONTAL;clp.bottomMargin=px(34);
        box.addView(cancel,clp);
        dlg.setContentView(box);

        HandlerThread thread=new HandlerThread("qr-cam");thread.start();
        Handler bg=new Handler(thread.getLooper());
        CameraDevice[] camRef=new CameraDevice[1];
        CameraCaptureSession[] sessRef=new CameraCaptureSession[1];
        ImageReader[] readerRef=new ImageReader[1];
        AtomicBoolean done=new AtomicBoolean(false);
        AtomicBoolean busy=new AtomicBoolean(false);

        dlg.setOnDismissListener(d->{
            done.set(true);
            try{if(sessRef[0]!=null)sessRef[0].close();}catch(Exception ignored){}
            try{if(camRef[0]!=null)camRef[0].close();}catch(Exception ignored){}
            try{if(readerRef[0]!=null)readerRef[0].close();}catch(Exception ignored){}
            thread.quitSafely();
        });

        Runnable startCam=()->{
            try{
                CameraManager cm=(CameraManager)getSystemService(CAMERA_SERVICE);
                if(cm==null){ui.post(()->{dlg.dismiss();status.setText("Kamera bulunamadı.");});return;}
                String camId=null;int sensorOrient=90;
                for(String id:cm.getCameraIdList()){
                    CameraCharacteristics cc=cm.getCameraCharacteristics(id);
                    Integer facing=cc.get(CameraCharacteristics.LENS_FACING);
                    if(facing!=null&&facing==CameraCharacteristics.LENS_FACING_BACK){
                        camId=id;Integer o=cc.get(CameraCharacteristics.SENSOR_ORIENTATION);if(o!=null)sensorOrient=o;break;
                    }
                }
                if(camId==null&&cm.getCameraIdList().length>0){
                    camId=cm.getCameraIdList()[0];
                    Integer o=cm.getCameraCharacteristics(camId).get(CameraCharacteristics.SENSOR_ORIENTATION);if(o!=null)sensorOrient=o;
                }
                if(camId==null){ui.post(()->{dlg.dismiss();status.setText("Kamera bulunamadı.");});return;}
                StreamConfigurationMap map=cm.getCameraCharacteristics(camId).get(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
                Size yuvSize=pickCameraSize(map!=null?map.getOutputSizes(ImageFormat.YUV_420_888):null,640,480);
                Size prevSize=pickCameraSize(map!=null?map.getOutputSizes(SurfaceTexture.class):null,1280,720);

                final int orient=sensorOrient;
                ui.post(()->{
                    int vw=preview.getWidth(),vh=preview.getHeight();
                    if(vw>0&&vh>0){
                        float sx=(float)vw/prevSize.getWidth(),sy=(float)vh/prevSize.getHeight();
                        Matrix mat=new Matrix();
                        if(orient==90||orient==270){
                            float scale=Math.max((float)vw/prevSize.getHeight(),(float)vh/prevSize.getWidth());
                            mat.setScale(prevSize.getHeight()*scale/vw,prevSize.getWidth()*scale/vh,vw/2f,vh/2f);
                        }else{
                            float scale=Math.max(sx,sy);
                            mat.setScale(prevSize.getWidth()*scale/vw,prevSize.getHeight()*scale/vh,vw/2f,vh/2f);
                        }
                        preview.setTransform(mat);
                    }
                });

                ImageReader ir=ImageReader.newInstance(yuvSize.getWidth(),yuvSize.getHeight(),ImageFormat.YUV_420_888,2);
                readerRef[0]=ir;
                ir.setOnImageAvailableListener(reader->{
                    Image img=null;
                    try{
                        img=reader.acquireLatestImage();
                        if(img==null||done.get()||!busy.compareAndSet(false,true))return;
                        Image.Plane yp=img.getPlanes()[0];
                        ByteBuffer buf=yp.getBuffer();
                        byte[] bytes=new byte[buf.remaining()];
                        buf.get(bytes);
                        int iw=img.getWidth(),ih=img.getHeight(),stride=yp.getRowStride();
                        img.close();img=null;
                        try{
                            String raw=QrDecoder.decodeYPlane(bytes,iw,ih,stride);
                            if(raw!=null){
                                String clean=ChatLink.normalizeCode(raw);
                                ChatLink.unpack(clean);
                                if(done.compareAndSet(false,true)){
                                    ui.post(()->{
                                        dlg.dismiss();
                                        code.setText(clean);
                                        toggle();
                                    });
                                }
                            }
                        }catch(Exception ignored){}
                        finally{busy.set(false);}
                    }catch(Exception ignored){busy.set(false);}
                    finally{if(img!=null)try{img.close();}catch(Exception ignored){}}
                },bg);

                SurfaceTexture st=preview.getSurfaceTexture();
                if(st==null)return;
                st.setDefaultBufferSize(prevSize.getWidth(),prevSize.getHeight());
                Surface previewSurf=new Surface(st);
                cm.openCamera(camId,new CameraDevice.StateCallback(){
                    public void onOpened(CameraDevice cam){
                        if(done.get()){cam.close();return;}
                        camRef[0]=cam;
                        try{
                            CaptureRequest.Builder b=cam.createCaptureRequest(CameraDevice.TEMPLATE_PREVIEW);
                            b.addTarget(previewSurf);b.addTarget(ir.getSurface());
                            b.set(CaptureRequest.CONTROL_AF_MODE,CaptureRequest.CONTROL_AF_MODE_CONTINUOUS_PICTURE);
                            cam.createCaptureSession(Arrays.asList(previewSurf,ir.getSurface()),new CameraCaptureSession.StateCallback(){
                                public void onConfigured(CameraCaptureSession s){
                                    if(done.get()){s.close();return;}
                                    sessRef[0]=s;
                                    try{s.setRepeatingRequest(b.build(),null,bg);}catch(Exception ignored){}
                                }
                                public void onConfigureFailed(CameraCaptureSession s){ui.post(dlg::dismiss);}
                            },bg);
                        }catch(Exception e){ui.post(dlg::dismiss);}
                    }
                    public void onDisconnected(CameraDevice cam){cam.close();}
                    public void onError(CameraDevice cam,int err){cam.close();ui.post(()->{dlg.dismiss();status.setText("Kamera açılamadı.");});}
                },bg);
            }catch(Exception e){ui.post(()->{dlg.dismiss();status.setText("Kamera açılamadı.");});}
        };

        preview.setSurfaceTextureListener(new TextureView.SurfaceTextureListener(){
            public void onSurfaceTextureAvailable(SurfaceTexture st,int w,int h){bg.post(startCam);}
            public void onSurfaceTextureSizeChanged(SurfaceTexture st,int w,int h){}
            public boolean onSurfaceTextureDestroyed(SurfaceTexture st){return true;}
            public void onSurfaceTextureUpdated(SurfaceTexture st){}
        });
        dlg.show();
    }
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
    protected void onStart(){
        super.onStart();active=true;render();
        long elapsed=SystemClock.elapsedRealtime()-checked;
        if(checked==0||elapsed>=21600000)updates.run();
        else ui.postDelayed(updates,21600000-elapsed);
    }
    protected void onStop(){
        active=false;scheduled=false;ui.removeCallbacks(refresh);
        ui.removeCallbacks(expire);ui.removeCallbacks(updates);super.onStop();
    }
    protected void onDestroy(){stop();ui.removeCallbacksAndMessages(null);super.onDestroy();}
}
