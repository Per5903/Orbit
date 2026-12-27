using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

partial class Orbit {
    // This state belongs to this window only. There is deliberately no field on
    // Catalog, Profile, a view model, a settings file, or any of the report types.
    SecureString partyCode;
    bool HasPartyCode {get{return partyCode!=null;}}
    DispatcherTimer partyExpiry;
    uint partyStamp;
    IntPtr partyOwner;
    const int PartyCodeLimit=32;
    const string CodeCopied="Код GPO скопирован. Вставьте его в игре. Через 30 секунд Orbit попробует очистить свою копию.";

    static bool ValidPartyCode(SecureString value){
        if(value==null||value.Length<3||value.Length>PartyCodeLimit)return false;
        IntPtr raw=Marshal.SecureStringToGlobalAllocUnicode(value);
        try{
            bool any=false;
            for(int i=0;i<value.Length;i++){
                int c=Marshal.ReadInt16(raw,2*i);
                if(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9')any=true;
                else if(c!='-'&&c!='_')return false;
            }
            return any;
        }finally{Marshal.ZeroFreeGlobalAllocUnicode(raw);}
    }

    void EditPartyCode(){
        if(DemoBlocked()||closedApp)return;
        var dialog=new Form(this,HasPartyCode?"Заменить код GPO":"Код сервера GPO",
            "Введите только код сервера, на который вам разрешён вход. Он останется в памяти до сброса или закрытия Orbit.");
        Gap(dialog.Body,T("Код сервера",13,Muted),16,6);
        // Accept one extra character, so a long paste cannot silently become a valid code.
        var field=new PasswordBox{MaxLength=PartyCodeLimit+1,PasswordChar='●',FontSize=15,
            Padding=new Thickness(10,8,10,8),Foreground=B(White),Background=B("#13151E"),
            BorderThickness=new Thickness(0),CaretBrush=B(White)};
        AutomationProperties.SetName(field,"Код сервера GPO");
        var shell=Framed(field,"#13151E",2,9,"#454053");
        Gap(dialog.Body,shell);
        Gap(dialog.Body,Wrapped("3–32 символа. Латинские буквы, цифры, дефис или подчёркивание. Пароли и ссылки сюда вводить нельзя.",12),7);
        Gap(dialog.Body,Wrapped("Только кнопка «Копировать» передаст код в буфер Windows. Его могут видеть другие приложения. Автовход использует отдельно разрешённое поле игры без буфера.",13),14);
        dialog.Loaded+=delegate{field.Focus();};
        SecureString next=null;
        try{
            if(!dialog.Run(delegate{
                var candidate=field.SecurePassword;
                if(!ValidPartyCode(candidate)){
                    candidate.Dispose();
                    dialog.Warn("Проверьте код. Нужны 3–32 символа и хотя бы одна буква или цифра.");
                    return false;
                }
                next=candidate;
                next.MakeReadOnly();
                return true;
            },"Применить"))return;
            AttachPartyCleanup();
            ResetPartyCode();
            partyCode=next;next=null;
            notice.Text="Код GPO задан до сброса или выхода из Orbit.";
            Draw();
        }finally{
            field.Clear();
            if(next!=null)next.Dispose();
        }
    }

    void AttachPartyCleanup(){
        if(partyExpiry==null){
            partyExpiry=new DispatcherTimer(DispatcherPriority.Normal);
            partyExpiry.Tick+=delegate{ExpirePartyClipboard();};
            // Registered after the normal close confirmations. Do not lose a
            // pending cleanup when the user cancels closing the main window.
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
                if(e.Cancel)return;
                ResetPartyCode();
                for(int i=0;partyStamp!=0&&i<3;i++){
                    System.Threading.Thread.Sleep(15);
                    ExpirePartyClipboard();
                }
                partyExpiry.Stop();
            };
        }
    }

    void CopyPartyCode(){
        if(DemoBlocked()||closedApp||!HasPartyCode)return;
        IntPtr owner=new WindowInteropHelper(this).Handle;
        uint stamp;
        if(!PartyClipboard.TrySet(owner,partyCode,out stamp)){
            notice.Text="Не удалось безопасно скопировать код. Проверьте буфер обмена и повторите вручную.";
            return;
        }
        partyOwner=owner;partyStamp=stamp;
        partyExpiry.Stop();
        partyExpiry.Interval=TimeSpan.FromSeconds(30);
        partyExpiry.Start();
        notice.Text=CodeCopied;
    }

    void ClearPartyCode(){
        if(DemoBlocked()||closedApp)return;
        ResetPartyCode();
        notice.Text=partyStamp==0?"Код GPO удалён из Orbit.":"Код удалён из Orbit. Буфер Windows занят, очистка повторится.";
        Draw();
    }

    void ResetPartyCode(){
        StopLobby();lobbyStatus="";
        if(gpoWorldEconomy)ClearPreviousMembers();
        gpoGroup.ClearMarks();
        if(partyCode!=null){partyCode.Dispose();partyCode=null;}
        if(partyStamp!=0)ExpirePartyClipboard();
    }

    void ExpirePartyClipboard(){
        if(partyExpiry!=null)partyExpiry.Stop();
        if(partyStamp==0||Isolated)return;
        if(!PartyClipboard.Finish(partyOwner,partyStamp)){
            // Opening can fail while another app briefly owns the clipboard lock.
            // Every retry checks ownership and sequence again while holding the lock.
            partyExpiry.Interval=TimeSpan.FromSeconds(1);
            partyExpiry.Start();
            return;
        }
        partyStamp=0;partyOwner=IntPtr.Zero;
        if(notice.Text==CodeCopied)notice.Text="Время копирования истекло. При необходимости скопируйте код снова.";
    }

    // No GetClipboardData. Inspect only the sequence number and owner while
    // exclusively holding the clipboard, including the final check before clearing.
    static class PartyClipboard {
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format,IntPtr data);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr memory);

        internal static bool StillOwned(IntPtr owner,uint stamp,IntPtr currentOwner,uint currentStamp){
            return owner!=IntPtr.Zero&&stamp!=0&&owner==currentOwner&&stamp==currentStamp;
        }

        // SetClipboardData accepts moveable HGLOBALs and takes ownership on success.
        // Allocate before clearing anything. Discard local copies on every failure.
        sealed class Block : IDisposable {
            readonly uint format;
            readonly int size;
            IntPtr memory;
            internal Block(uint kind,SecureString secret=null){
                if(kind==0)throw new InvalidOperationException();
                format=kind;
                size=secret==null?4:2*(secret.Length+1);
                memory=GlobalAlloc(0x42,(UIntPtr)(uint)size); // GMEM_MOVEABLE | GMEM_ZEROINIT
                if(memory==IntPtr.Zero)throw new InvalidOperationException();
                if(secret==null)return; // A zero DWORD opts out of history and cloud sync.
                try{
                    IntPtr p=GlobalLock(memory);
                    if(p==IntPtr.Zero)throw new InvalidOperationException();
                    try{
                        IntPtr raw=Marshal.SecureStringToGlobalAllocUnicode(secret);
                        try{
                            for(int i=0;i<size-2;i+=2)Marshal.WriteInt16(p,i,Marshal.ReadInt16(raw,i));
                        }finally{Marshal.ZeroFreeGlobalAllocUnicode(raw);}
                    }finally{GlobalUnlock(memory);}
                }catch{Dispose();throw;}
            }
            internal bool Publish(){
                if(SetClipboardData(format,memory)==IntPtr.Zero)return false;
                memory=IntPtr.Zero;
                return true;
            }
            public void Dispose(){
                if(memory==IntPtr.Zero)return;
                IntPtr p=GlobalLock(memory);
                if(p!=IntPtr.Zero){
                    for(int i=0;i<size;i+=2)Marshal.WriteInt16(p,i,0);
                    GlobalUnlock(memory);
                }
                GlobalFree(memory);memory=IntPtr.Zero;
            }
        }

        internal static bool TrySet(IntPtr owner,SecureString value,out uint stamp){
            stamp=0;
            if(Isolated||owner==IntPtr.Zero||!ValidPartyCode(value))return false;
            try{
                using(var exclude=new Block(RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing")))
                using(var history=new Block(RegisterClipboardFormat("CanIncludeInClipboardHistory")))
                using(var cloud=new Block(RegisterClipboardFormat("CanUploadToCloudClipboard")))
                using(var text=new Block(13,value)){ // CF_UNICODETEXT
                    if(!OpenClipboard(owner))return false;
                    try{
                        if(!EmptyClipboard())return false;
                        bool valid=false;
                        try{
                            if(!exclude.Publish()||!history.Publish()||!cloud.Publish()||!text.Publish())return false;
                            uint id=GetClipboardSequenceNumber();
                            if(id==0||GetClipboardOwner()!=owner)return false;
                            stamp=id;valid=true;
                            return true;
                        }finally{if(!valid)EmptyClipboard();}
                    }finally{CloseClipboard();}
                }
            }catch(InvalidOperationException){return false;}
        }

        // true means no further action is necessary. A changed clipboard
        // belongs to the user, even if the user copied the same code again.
        internal static bool Finish(IntPtr owner,uint stamp){
            if(Isolated||owner==IntPtr.Zero||stamp==0)return true;
            if(!OpenClipboard(owner))return false;
            try{
                if(!StillOwned(owner,stamp,GetClipboardOwner(),GetClipboardSequenceNumber()))return true;
                return EmptyClipboard();
            }finally{CloseClipboard();}
        }
    }
}
