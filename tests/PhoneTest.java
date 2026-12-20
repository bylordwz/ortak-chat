package app.ortakchat.mobile;
import java.io.*;
public final class PhoneTest {
    public static void main(String[] args)throws Exception {
        String code=new BufferedReader(new InputStreamReader(System.in)).readLine();
        try(ChatLink bad=new ChatLink()){
            char c=code.charAt(code.length()-1);
            bad.open(code.substring(0,code.length()-1)+(c=='T'?'F':'T'));
            try{bad.read();throw new AssertionError("incorrect code accepted");}catch(EOFException expected){}
        }
        try(ChatLink link=new ChatLink()){
            link.open(code);
            String first=link.read(),second=link.read(),third=link.read();
            if(!first.contains("init")||!first.contains("Merhaba")||first.contains("avatar-secret")||!second.contains("Selam")||!third.contains("Sabit")||!link.read().contains("gift-update")||!link.read().contains("clear"))throw new AssertionError();
        }
        System.out.println("Android client: wrong code rejected, encrypted session, initial messages, live message, pin, gift update and clear passed.");
    }
}
