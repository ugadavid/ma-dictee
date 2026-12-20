using System.Runtime.InteropServices;

namespace MaDictee;

// Publier CF_UNICODETEXT sans format enrichi. Après publication, relire
// uniquement notre propre bloc et retenir la génération de cette copie.
internal static class PlainText
{
    const uint UnicodeText=13;
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint format,nint data);
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint flags,nuint size);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll")] static extern nint GlobalFree(nint handle);

    internal static bool Unchanged(uint stamp)=>stamp!=0&&GetClipboardSequenceNumber()==stamp;

    internal static bool Copy(nint owner,string value,out uint stamp){
        stamp=0;
        var bytes=System.Text.Encoding.Unicode.GetBytes(value+"\0");
        var handle=GlobalAlloc(2,(nuint)bytes.Length);
        if(handle==0)return false;
        try{
            var dest=GlobalLock(handle);
            if(dest==0)return false;
            try{Marshal.Copy(bytes,0,dest,bytes.Length);}
            finally{GlobalUnlock(handle);}
            if(!OpenClipboard(owner))return false;
            try{
                if(!EmptyClipboard()||SetClipboardData(UnicodeText,handle)==0)return false;
                handle=0; // le bloc appartient maintenant à Windows
            }finally{CloseClipboard();}
            // Windows peut matérialiser les formats texte dérivés à la fermeture.
            // Reprendre le verrou et vérifier le propriétaire avant toute lecture.
            if(!OpenClipboard(owner))return false;
            try{
                if(GetClipboardOwner()!=owner)return false;
                var block=GetClipboardData(UnicodeText);
                if(block==0)return false;
                var ptr=GlobalLock(block);
                if(ptr==0)return false;
                try{if(Marshal.PtrToStringUni(ptr)!=value)return false;}
                finally{GlobalUnlock(block);}
                stamp=GetClipboardSequenceNumber();
            }finally{CloseClipboard();}
            return Unchanged(stamp);
        }finally{if(handle!=0)GlobalFree(handle);}
    }
}
