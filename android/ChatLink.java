package app.ortakchat.mobile;
import java.io.*;
import java.net.*;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import javax.crypto.*;
import javax.crypto.spec.*;

public final class ChatLink implements Closeable {
    private final Socket socket=new Socket();
    private DataInputStream input;
    private byte[] key;
    private int index;
    static String normalizeCode(String raw) {
        if (raw == null) return "";
        String t = raw.trim();
        int q = t.toLowerCase(java.util.Locale.ROOT).indexOf("code=");
        if (q >= 0) {
            t = t.substring(q + 5);
            int amp = t.indexOf('&');
            if (amp >= 0) t = t.substring(0, amp);
        }
        return t;
    }
    static byte[] unpack(String code) throws IOException {
        String s=normalizeCode(code).trim().toUpperCase(java.util.Locale.ROOT).replaceAll("[\\s-]","").replace('O','0').replace('I','1').replace('L','1');
        if(s.length()!=32)throw new IOException();
        byte[] data=new byte[20];
        int n=0,bits=0,p=0;
        for(char c:s.toCharArray()){
            int val="0123456789ABCDEFGHJKMNPQRSTVWXYZ".indexOf(c);
            if(val<0)throw new IOException();
            n=(n<<5)|val;
            bits+=5;
            if(bits>=8){bits-=8;data[p++]=(byte)(n>>>bits);}
        }
        if(!InetAddress.getByAddress(Arrays.copyOf(data,4)).isSiteLocalAddress())throw new IOException();
        return data;
    }
    static byte[] tag(byte[] secret,String kind,byte[] nonce) throws Exception {
        Mac mac=Mac.getInstance("HmacSHA256");
        mac.init(new SecretKeySpec(secret,"HmacSHA256"));
        mac.update(kind.getBytes(StandardCharsets.US_ASCII));
        return mac.doFinal(nonce);
    }
    public void open(String code)throws Exception{
        byte[] data=unpack(code),secret=Arrays.copyOfRange(data,4,20);
        InetAddress host=InetAddress.getByAddress(Arrays.copyOf(data,4));
        socket.connect(new InetSocketAddress(host,4851),5500);
        socket.setSoTimeout(6500);
        input=new DataInputStream(new BufferedInputStream(socket.getInputStream()));
        byte[] nonce=new byte[32];
        input.readFully(nonce);
        key=tag(secret,"chat",nonce);
        socket.getOutputStream().write(tag(secret,"client",nonce));
        Arrays.fill(data,(byte)0);
        Arrays.fill(secret,(byte)0);
    }
    public String read()throws Exception {
        int length=input.readInt();
        if(length<16||length>512*1024)throw new IOException();
        byte[] msg=new byte[length];
        input.readFully(msg);
        byte[] iv=ByteBuffer.allocate(12).putInt(8,index++).array();
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.DECRYPT_MODE,new SecretKeySpec(key,"AES"),new GCMParameterSpec(128,iv));
        byte[] plain=c.doFinal(msg);
        socket.setSoTimeout(35000);
        return new String(plain,StandardCharsets.UTF_8);
    }
    public void close(){
        try{socket.close();}catch(IOException ignored){}
    }
}
