using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;
using System.Reflection;
[assembly:AssemblyVersion("2.0.1.0")]
[assembly:AssemblyProduct("Entrain")]
namespace Entrain {
public struct Pad {
 public uint Packet;
 public ushort Keys;
 public byte LT, RT;
 public short LX,LY,RX,RY;
 public bool Press(int mask){return (Keys & mask)!=0;}
 public static float Axis(short v){return v<0?v/32768f:v/32767f;}
}
static class Lang {
 const string path=@"HKEY_CURRENT_USER\Software\EntrainMonitor";
 [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();
 static string WindowsLanguage(){
  try{return System.Globalization.CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).TwoLetterISOLanguageName;}
  catch(ArgumentException){return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;}
 }
 public static string Mode="auto";
 public static volatile bool English;
 public static bool Resolve(string choice,string windows){
  return choice=="en"||(choice!="ru"&&windows!="ru");
 }
 public static void Load(){
  string value=null;
  try{value=Registry.GetValue(path,"Language","auto") as string;}catch(Exception){}
  Use(value,false);
 }
 public static bool Use(string value,bool persist){
  Mode=value=="en"||value=="ru"?value:"auto";
  English=Resolve(Mode,WindowsLanguage());
  if(persist)try{Registry.SetValue(path,"Language",Mode);}catch(Exception){return false;}
  return true;
 }
 public static string T(string ru,string en){return English?en:ru;}
 public static string Caption(){return (Mode=="auto"?"Auto • ":"")+(English?"EN":"RU")+"  ▼";}
}
static class Input {
 static string sessionTarget;
 public static ulong Target(){
  string id=sessionTarget;
  if(id==null)try{id=Registry.GetValue(@"HKEY_CURRENT_USER\Software\EntrainMonitor","TargetAddress","") as string;}
  catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(IOException){}
  ulong value;
  return UInt64.TryParse(id,System.Globalization.NumberStyles.HexNumber,null,out value)?value:0;
 }
 static void SaveTarget(string id){
  sessionTarget=id;
  try{Registry.SetValue(@"HKEY_CURRENT_USER\Software\EntrainMonitor","TargetAddress",id);}
  catch(Exception){Log(Lang.T("Выбор сохранён только до выхода из программы","Selection saved for this session only"));}
 }
 [DllImport("xinput1_4.dll")] static extern int XInputGetState(int index,out Pad state);
 public static int Read(int preferred,out Pad pad){
  for(int n=0;n<4;n++){
   int slot=(preferred+n)%4;
   if(XInputGetState(slot,out pad)==0)return slot;
  }
  pad=new Pad();return -1;
 }
 // Only retry the HID service of a user's previously authenticated device.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Device {
  public int Size; public ulong Address; public int Kind,Connected,Saved,Authenticated;
  [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)]public byte[] Times;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=248)]public string Name;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Search {public int Size,Auth,Saved,Unknown,Connected,Scan;public byte Duration;public IntPtr Radio;}
 [DllImport("bthprops.cpl")]static extern IntPtr BluetoothFindFirstDevice(ref Search s,ref Device d);
 [DllImport("bthprops.cpl")]static extern bool BluetoothFindNextDevice(IntPtr h,ref Device d);
 [DllImport("bthprops.cpl")]static extern bool BluetoothFindDeviceClose(IntPtr h);
 [DllImport("bthprops.cpl")]static extern int BluetoothSetServiceState(IntPtr radio,ref Device d,ref Guid service,int flags);
 [DllImport("bthprops.cpl")]static extern int BluetoothAuthenticateDeviceEx(IntPtr hwnd,IntPtr radio,ref Device dev,IntPtr oob,int req);
 [DllImport("bthprops.cpl",SetLastError=true)] static extern int BluetoothEnumerateInstalledServices(IntPtr h,ref Device d,ref int count,[Out] Guid[] services);
 [DllImport("bthprops.cpl")] static extern int BluetoothRemoveDevice(ref ulong addr);
 static Guid hid=new Guid("00001124-0000-1000-8000-00805f9b34fb");
 public static readonly string LogPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EntrainMonitor","events-v2.txt");
 static object gate=new object();
 public static void Log(string text){
  lock(gate)try{
   Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
   if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>262144)File.WriteAllText(LogPath,"");
   File.AppendAllText(LogPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+text+Environment.NewLine);
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
 }
 public static void Recent(){Thread.Sleep(1200);try{if(Target()!=0)History(Target());}catch(Exception){Log(Lang.T("Нет доступа к настройкам","Cannot access settings"));}}
 static void History(ulong addr){
  try{
   string hex=addr.ToString("X12");
   using(var log=new EventLog("System")){
    int n=log.Entries.Count;int shown=0;
    for(int i=n-1;i>=Math.Max(0,n-250);i--){
     var e=log.Entries[i];
     if(e.TimeGenerated<DateTime.Now.AddHours(-12))break;
     if(e.Source!="HidBth"&&e.Source!="BTHUSB"&&e.Source!="BTHMINI")continue;
     int id=(int)(e.InstanceId&65535);
     bool match=e.Message.Replace(":","").Replace("-","").ToUpperInvariant().Contains(hex);
     if(match||e.Source=="HidBth"){
      Log(e.TimeGenerated.ToString("HH:mm:ss")+" "+e.Source+" "+id+(match?Lang.T(" • выбранный Xbox"," • selected Xbox"):Lang.T(" • устройство не определено"," • unknown device"))); if(match||++shown>=3)break;
     }
    }
   }
  }catch(Exception e){Log(Lang.T("Журнал Windows недоступен • ","Windows event log unavailable • ")+e.GetType().Name);}
 }

 public static bool Eligible(string name,bool connected,bool fresh){
  return (name=="Xbox Wireless Controller"||name=="Entrain")&&(connected||fresh);
 }
 [DllImport("bthprops.cpl", SetLastError=true)] static extern IntPtr BluetoothFindFirstRadio(ref int size,out IntPtr radio);
 [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr handle);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static bool HasRadio(){
  int size=4;IntPtr radio;
  var handle=BluetoothFindFirstRadio(ref size,out radio);
  if(handle==IntPtr.Zero)return false;
  CloseHandle(radio);BluetoothFindRadioClose(handle);return true;
 }
 public static string Choose(Func<string,bool> ask,Action<string> progress){
  if(!HasRadio())return Lang.T("Включите Bluetooth в Windows","Turn on Bluetooth in Windows");
  progress(Lang.T("Поиск Xbox по Bluetooth…","Searching for Xbox over Bluetooth…"));
  for(int pass=0;pass<3;pass++){
   var q=new Search{Size=Marshal.SizeOf(typeof(Search)),Auth=1,Connected=1,Saved=1,Unknown=1,Scan=1,Duration=2};
   var d=new Device{Size=Marshal.SizeOf(typeof(Device))};
   var h=BluetoothFindFirstDevice(ref q,ref d);
   var hits=new System.Collections.Generic.List<Device>();
   string other="";
   if(h!=IntPtr.Zero)try{
    do{
     if(Eligible(d.Name,d.Connected!=0,Fresh(d)))hits.Add(d);
     if((d.Name=="Gamepad"||d.Name=="Pro Controller")&&Fresh(d))other=d.Name;
    }while(BluetoothFindNextDevice(h,ref d));
   }finally{BluetoothFindDeviceClose(h);}
   if(hits.Count==0){
    if(pass==2)return other!=""?Lang.T("Режим ","Mode • ")+other+Lang.T(" • нужен Xbox"," • switch to Xbox"):Lang.T("Нет Xbox • повторите шаги 1–3","No Xbox found • repeat steps 1–3");
    continue;
   }
   foreach(Device pad in hits){
    string id=pad.Address.ToString("X12");
    if(!ask(Lang.T("Это ваш ","Is this your ")+pad.Name+" ("+id+")?\n\n"+(pad.Authenticated==0?Lang.T("Создать пару и запомнить этот контроллер?","Pair with this controller and remember it?"):Lang.T("Запомнить этот контроллер для восстановления?","Remember this controller for recovery?"))+Lang.T("\n\nЕсли не уверены, нажмите «Нет» и выключите остальные геймпады.","\n\nIf unsure, decline and turn off other controllers.")))continue;
    if(pad.Authenticated!=0){
    SaveTarget(id);
    Reset();
     return Live()?Lang.T("Готово","Ready"):Diagnose(true,ask,progress);
    }
    if(Live())return Lang.T("Отключите другие контроллеры","Disconnect other controllers");
    Device current;
    if(!Find(pad.Address,false,out current)||(!Fresh(current)&&current.Connected==0)){
     if(!Find(pad.Address,true,out current)||(!Fresh(current)&&current.Connected==0))return Lang.T("Повторите поиск","Try searching again");
    }
    if(current.Authenticated!=0)return Lang.T("Проверьте ввод","Check input");
    progress(Lang.T("Создаю пару Xbox…","Pairing Xbox…"));
    int rc=BluetoothAuthenticateDeviceEx(IntPtr.Zero,IntPtr.Zero,ref current,IntPtr.Zero,5);
    Log(Lang.T("Первая пара • код ","First pairing • code ")+rc);
    if(rc!=0)return Lang.T("Ошибка пары ","Pairing error ")+rc+Lang.T(" • повторите"," • try again");
    SaveTarget(id);
    Reset();
    int code=BluetoothSetServiceState(IntPtr.Zero,ref current,ref hid,1);
    Log(Lang.T("Первый запрос HID • код ","First HID request • code ")+code);
    progress(Lang.T("Жду сигнал XInput…","Waiting for XInput…"));
    return WaitPad(50)?Lang.T("Есть сигнал XInput","XInput detected"):Lang.T("Нет ввода • HID ","No input • HID ")+code;
   }
   return Lang.T("Выбор отменён","Selection canceled");
  }
  return Lang.T("Проверьте Bluetooth","Check Bluetooth");
 }
 static bool Find(ulong pin,bool scan,out Device found){
  found=new Device(); if(pin==0)return false;
  var s=new Search{Size=Marshal.SizeOf(typeof(Search)),Auth=1,Connected=1,Saved=1,Unknown=1,Scan=scan?1:0,Duration=2};
  var d=new Device{Size=Marshal.SizeOf(typeof(Device))};
  var h=BluetoothFindFirstDevice(ref s,ref d);
  if(h==IntPtr.Zero)return false;
  try{do{if(pin==d.Address&&(d.Name=="Xbox Wireless Controller"||d.Name=="Entrain")){found=d;return true;}}while(BluetoothFindNextDevice(h,ref d));}
  finally{BluetoothFindDeviceClose(h);}
  return false;
 }
 static bool Fresh(Device d){
  if(d.Times==null)return false;
  try{var b=d.Times;var seen=new DateTime(BitConverter.ToUInt16(b,0),BitConverter.ToUInt16(b,2),BitConverter.ToUInt16(b,6),BitConverter.ToUInt16(b,8),BitConverter.ToUInt16(b,10),BitConverter.ToUInt16(b,12),DateTimeKind.Utc);
   return Math.Abs((DateTime.UtcNow-seen).TotalSeconds)<8;
  }catch(ArgumentException){return false;}
 }
 static int Hid(ref Device d){
  var ids=new Guid[32];int n=ids.Length;
  int rc=BluetoothEnumerateInstalledServices(IntPtr.Zero,ref d,ref n,ids);
  if(rc!=0){Log(Lang.T("Список HID • код ","HID service list • code ")+rc);return -1;}
  return Array.IndexOf(ids,hid)>=0?1:0;
 }
 public static int ActiveCount(){int n=0;Pad v;for(int i=0;i<4;i++)if(XInputGetState(i,out v)==0)n++;return n;}
 static bool Live(){Pad v;return Read(0,out v)>=0;}
 static bool WaitPad(int ticks){for(int i=0;i<ticks;i++){if(Live())return true;Thread.Sleep(200);}return Live();}
 static DateTime next=DateTime.MinValue;
 static int failures;
 static string last="";
 public static string Diagnose(bool manual,Func<string,bool> ask,Action<string> progress){
  ulong pin=Target();if(pin==0)return manual?Choose(ask,progress):Lang.T("Нажмите «Найти Xbox»","Click Find Xbox");
  if(manual&&!HasRadio())return Lang.T("Включите Bluetooth в Windows","Turn on Bluetooth in Windows");
  if(manual)History(pin);
  Device d;bool found=Find(pin,false,out d);
  string now=!found||d.Authenticated==0?Lang.T("Пары нет","Not paired"):d.Connected!=0?Lang.T("Bluetooth подключён","Bluetooth connected"):Lang.T("Xbox выключен или вне связи","Xbox off or out of range");
  if(now!=last){Log(now);last=now;}
  if(Live())return Lang.T("Есть сигнал XInput","XInput detected");
  if(found&&d.Authenticated!=0){
   int installed=Hid(ref d);
   if(manual)Log("HID "+installed);
   if(manual&&installed==1&&d.Connected==0){
    progress(Lang.T("Нажмите Home • жду 8 с","Press Home within 8 seconds"));
    if(WaitPad(40))return Lang.T("Есть сигнал XInput","XInput detected");
    if(!Find(pin,false,out d)||d.Authenticated==0)return Lang.T("Пара потеряна • Вылечить","Pairing lost • click Repair");
   }
   if(d.Connected==0&&installed==1&&!manual)return Lang.T("Ожидаю Home","Waiting for Home");
   if(d.Connected!=0&&WaitPad(8))return Lang.T("Есть сигнал XInput","XInput detected");
   if(!manual&&DateTime.UtcNow<next)return Lang.T("Нет ввода • Вылечить","No input • click Repair");
   if(manual||installed==0||d.Connected!=0){
    if(Live())return Lang.T("Есть сигнал XInput","XInput detected");
    progress(Lang.T("Включаю HID…","Enabling HID…"));
    int rc=BluetoothSetServiceState(IntPtr.Zero,ref d,ref hid,1);
    Log(Lang.T("Включение HID • код ","Enable HID • code ")+rc);
    if(WaitPad(manual?25:10)){Reset();return Lang.T("Есть сигнал XInput","XInput detected");}
    failures++;next=DateTime.UtcNow.AddSeconds(failures>=3?180:25);
    if(!manual)return rc==0?Lang.T("HID запрошен • жду ввода","HID requested • waiting for input"):Lang.T("Нет ввода • HID ","No input • HID ")+rc;
   }
   if(!ask(Lang.T("XInput не появился. Для новой пары выключите геймпад, зажмите левую кнопку (Y или X), затем SYNC на 2 секунды. Когда быстро замигает, подтвердите поиск. Старая пара пока сохранится.","No XInput signal. Turn the controller off. Hold the left face button (Y or X), then hold SYNC for two seconds. When the light flashes rapidly, confirm to search. Your current pairing will stay in place for now.")))return Lang.T("Ожидаю Home","Waiting for Home");
  }else if(!manual)return Lang.T("Нет пары • Вылечить","Not paired • click Repair");
  else if(!ask(Lang.T("Включите частое мигание (левая кнопка, затем SYNC на 2 секунды). Подключить сохранённый Xbox …","Hold the left face button, then hold SYNC for two seconds until the light flashes rapidly. Connect to the saved Xbox ending in …")+pin.ToString("X12").Substring(8)+"?"))return Lang.T("Поиск отменён","Search canceled");
  progress(Lang.T("Поиск Xbox • левая + SYNC","Finding Xbox • left button + SYNC"));
  bool removed=false;
  for(int i=0;i<6;i++){
   if(Live())return Lang.T("Есть сигнал XInput","XInput detected");
   if(!Find(pin,true,out d)||!Fresh(d))continue;
   if(d.Authenticated!=0){
    if(removed||i==5)continue;
    if(!ask(Lang.T("Заново создать пару Xbox …","Re-pair the Xbox ending in …")+pin.ToString("X12").Substring(8)+Lang.T("? Старая пара будет удалена. Если связь оборвётся, потребуется снова зажать левую кнопку и SYNC.","? This will remove the existing pairing. If the connection drops, hold the left face button and SYNC again.")))return Lang.T("Пара сохранена","Existing pairing kept");
    if(!Find(pin,true,out d)||!Fresh(d)||d.Authenticated==0||Live())return Lang.T("Пара сохранена","Existing pairing kept");
    int del=BluetoothRemoveDevice(ref pin);Log(Lang.T("Удаление пары • код ","Remove pairing • code ")+del);
    if(del!=0)return Lang.T("Удаление • код ","Removal error ")+del;
    removed=true;Thread.Sleep(800);continue;
   }
   progress(Lang.T("Сопряжение Xbox…","Pairing Xbox…"));
   int pair=BluetoothAuthenticateDeviceEx(IntPtr.Zero,IntPtr.Zero,ref d,IntPtr.Zero,5);
   Log(Lang.T("Сопряжение • код ","Pairing • code ")+pair);
   if(pair==258&&i<4){Thread.Sleep(800);continue;}
   if(pair!=0)return Lang.T("Ошибка пары ","Pairing error ")+pair+Lang.T(" • левая + SYNC"," • left button + SYNC");
   int code=BluetoothSetServiceState(IntPtr.Zero,ref d,ref hid,1);
   Log(Lang.T("HID после пары • код ","HID after pairing • code ")+code);
   progress(Lang.T("Жду XInput…","Waiting for XInput…"));
   if(WaitPad(50)){Reset();return Lang.T("Есть сигнал XInput","XInput detected");}
   return Lang.T("Нет XInput • HID ","No XInput • HID ")+code;
  }
  return Lang.T("Повторите шаги 1 и 2","Repeat steps 1 and 2");
 }
 public static void Reset(){failures=0;next=DateTime.MinValue;last="";}
 public static string Link(){
  if(Target()==0)return Lang.T("Выберите геймпад","Select a controller");
  Device d;if(!Find(Target(),false,out d)||d.Authenticated==0)return Lang.T("Нет пары","Not paired");
  int h=Hid(ref d);
  return (d.Connected!=0?Lang.T("BT есть","BT linked"):Lang.T("BT нет","BT offline"))+(h==1?Lang.T("   HID есть","   HID on"):h==0?Lang.T("   HID нет","   HID off"):"   HID ?");
 }


}
class MonitorForm:Form {
 const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static Color bg=Hex(0x10151e), panel=Hex(0x192230), ink=Hex(0xf1f6fc),muted=Hex(0xa6b8ce),mint=Hex(0x68ebc1),blue=Hex(0x88baff),orange=Hex(0xffad73);
 static Color Hex(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
 Pad pad;int slot=-1;bool xbox,guide,demo,quit;
 readonly byte[,] traces=new byte[2,220];
 readonly bool[,] seen=new bool[2,256];
 int head;int[] counts=new int[2];
 Graphics g;NotifyIcon tray;Icon ready,idle;
 Button labels,help,langButton,logButton,hideButton;
 readonly ContextMenuStrip languages=new ContextMenuStrip();
 string ActionTitle(){return working?Lang.T("Подождите…","Please wait…"):choosing?Lang.T("Найти Xbox","Find Xbox"):slot>=0?Lang.T("Начать тест","Start test"):Lang.T("Вылечить","Repair");}
 void SetLang(string mode,bool save){
  bool ok=Lang.Use(mode,save);
  langButton.Text=Lang.Caption();
  foreach(ToolStripMenuItem item in languages.Items)item.Checked=(string)item.Tag==Lang.Mode;
  labels.Text=xbox?Lang.T("Надписи  •  Xbox","Labels  •  Xbox"):Lang.T("Надписи  •  Entrain","Labels  •  Entrain");
  help.Text=guide?Lang.T("К графикам","Show charts"):Lang.T("Как подключить","How to connect");
  logButton.Text=Lang.T("Журнал","Log");hideButton.Text=Lang.T("В трей","Hide to tray");
  heal.Text=ActionTitle();
  status=choosing?Lang.T("Включите режим сопряжения","Enter pairing mode"):Lang.T("Ожидаю Home","Waiting for Home");
  link=chosen==0?Lang.T("Выберите геймпад","Select a controller"):"Bluetooth…";
  refresh=DateTime.MinValue;
  if(tray!=null){
   if(slot<0)tray.Text=Lang.T("Entrain • Ожидание","Entrain • Waiting");
   foreach(ToolStripItem v in tray.ContextMenuStrip.Items){
    var t=v.Tag as string[];if(t!=null)v.Text=t[Lang.English?1:0];
   }
  }
  Invalidate();
  if(!ok)MessageBox.Show(this,Lang.T("Не удалось сохранить язык. Выбор действует до выхода.","Could not save your language. Your choice applies for this session."));
 }
 void AddLanguage(string mode,string text){
  var option=new ToolStripMenuItem(text){Tag=mode,Checked=Lang.Mode==mode};
  option.Click+=delegate{SetLang(mode,true);};languages.Items.Add(option);
 }
 static ToolStripMenuItem Entry(string ru,string en,EventHandler click){
  return new ToolStripMenuItem(Lang.T(ru,en),null,click){Tag=new string[]{ru,en}};
 }
 bool Confirm(string message){
  using(var box=new Form{Text="Entrain Monitor",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=bg,ForeColor=ink,ClientSize=new Size(500,242)}){
   var question=new Label{Bounds=new Rectangle(22,16,456,158),Text=message,Font=new Font("Segoe UI",11),UseMnemonic=false};
   var yes=new Button{Bounds=new Rectangle(180,184,147,40),Text=Lang.T("Подтвердить","Confirm"),DialogResult=DialogResult.Yes,FlatStyle=FlatStyle.Flat,ForeColor=bg,BackColor=mint};
   var no=new Button{Bounds=new Rectangle(338,184,140,40),Text=Lang.T("Нет","No"),DialogResult=DialogResult.No,FlatStyle=FlatStyle.Flat,BackColor=panel};
   box.Controls.AddRange(new Control[]{question,no,yes});box.AcceptButton=no;box.CancelButton=no;box.ActiveControl=no;
   return box.ShowDialog(this)==DialogResult.Yes;
  }
 }
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 DateTime retryAt;DateTime online;volatile bool busy;

 string status=Lang.T("Проверяю…","Checking…"),link="Bluetooth…";
 bool checking,queued,passed,choosing,working; ulong chosen;
 int mask,cycles,losses;
 DateTime refresh;
 Button heal;
 void ShowStatus(string text){
  try{BeginInvoke((Action)delegate{status=text;Invalidate();});}catch(InvalidOperationException){}
 }
 void SearchPad(bool manual){
  if(busy){if(manual&&!working)queued=true;return;}
  if(manual&&chosen==0)choosing=true;
  if(slot>=0&&!choosing){if(manual){guide=false;help.Text=Lang.T("Как подключить","How to connect");mask=0;passed=false;online=DateTime.UtcNow;Clear();Input.Log(Lang.T("Начат тест вручную","Manual test started"));Invalidate();}return;}
  bool select=manual&&choosing;bool languageAtStart=Lang.English;
  working=manual;busy=true;
  if(manual){guide=true;langButton.Enabled=false;languages.Enabled=false;help.Text=Lang.T("К графикам","Show charts");heal.Enabled=false;help.Enabled=false;}
  status=manual?Lang.T("Диагностика…","Running diagnostics…"):Lang.T("Проверка связи…","Checking connection…");Invalidate();
  ThreadPool.QueueUserWorkItem(delegate{
   string outcome;
   try{Func<string,bool> confirm=delegate(string q){
    return (bool)Invoke((Func<bool>)(()=>Confirm(q)));
   };outcome=select?Input.Choose(confirm,ShowStatus):Input.Diagnose(manual,confirm,ShowStatus);}catch(Exception e){outcome=Lang.T("Ошибка Bluetooth","Bluetooth error");Input.Log(e.GetType().Name);}
   if(manual)Input.Log(outcome);
   try{BeginInvoke((Action)delegate{busy=false;working=false;langButton.Enabled=true;languages.Enabled=true;heal.Enabled=true;help.Enabled=true;
   if(manual){chosen=Input.Target();choosing=chosen==0;refresh=DateTime.MinValue;
    if(slot>=0&&chosen!=0){mask=0;passed=false;online=DateTime.UtcNow;guide=false;help.Text=Lang.T("Как подключить","How to connect");}}
   retryAt=DateTime.UtcNow.AddSeconds(manual?25:5);if(languageAtStart==Lang.English)status=outcome;Invalidate();if(queued){queued=false;SearchPad(true);}});}catch(InvalidOperationException){}
  });
 }
 void Probe(){
  if(checking||busy||DateTime.UtcNow<refresh)return;
  bool initialLanguage=Lang.English;
  checking=true;refresh=DateTime.UtcNow.AddSeconds(3);
  ThreadPool.QueueUserWorkItem(delegate{
   string info;
   try{info=Input.ActiveCount()>1?Lang.T("Несколько XInput","Multiple controllers"):Input.Link();}catch(Exception){info=Lang.T("BT недоступен","BT unavailable");}
   try{BeginInvoke((Action)delegate{checking=false;if(initialLanguage==Lang.English)link=info;else refresh=DateTime.MinValue;});}catch(InvalidOperationException){}
  });
 }
 void Verify(){
  if(slot<0)return;
  if(pad.LT>48)mask|=1;if(pad.RT>48)mask|=2;
  if(Math.Abs((int)pad.LX)>9000||Math.Abs((int)pad.LY)>9000)mask|=4;
  if(Math.Abs((int)pad.RX)>9000||Math.Abs((int)pad.RY)>9000)mask|=8;
  if(!choosing&&!passed&&mask==15&&(DateTime.UtcNow-online).TotalSeconds>=35&&link==Lang.T("BT есть   HID есть","BT linked   HID on")&&Input.ActiveCount()==1){
   passed=true;cycles++;Input.Log(Lang.T("35 с • оба стика и курка • тест ","35 s • both sticks and triggers • test ")+cycles);
  }
 }
 void Journal(){
  Input.Log(Lang.T("Открыт журнал диагностики","Diagnostic log opened"));
  if(File.Exists(Input.LogPath))Process.Start("notepad.exe","\""+Input.LogPath+"\"");
 }
 public MonitorForm(bool preview){
  demo=preview;Text="Entrain Monitor 2.0.1 • Beta";BackColor=bg;ForeColor=ink;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(960,646);DoubleBuffered=true;
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  ready=new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("on"));
  idle=new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("off"));Icon=ready;
  AddLanguage("auto","Auto • Windows");AddLanguage("ru","Русский");AddLanguage("en","English");
  langButton=Btn(167,29,123,Lang.Caption(),delegate{languages.Show(langButton,0,langButton.Height);});
  langButton.AccessibleName="Language / Язык";
  labels=Btn(30,580,207,Lang.T("Надписи  •  Entrain","Labels  •  Entrain"),delegate{xbox=!xbox;labels.Text=xbox?Lang.T("Надписи  •  Xbox","Labels  •  Xbox"):Lang.T("Надписи  •  Entrain","Labels  •  Entrain");Invalidate();});
  help=Btn(246,580,200,Lang.T("Как подключить","How to connect"),delegate{guide=!guide;help.Text=guide?Lang.T("К графикам","Show charts"):Lang.T("Как подключить","How to connect");Invalidate();});
  heal=Btn(455,580,157,Lang.T("Вылечить","Repair"),delegate{SearchPad(true);});heal.BackColor=mint;heal.ForeColor=bg;
  logButton=Btn(621,580,160,Lang.T("Журнал","Log"),delegate{Journal();});
  hideButton=Btn(790,580,140,Lang.T("В трей","Hide to tray"),delegate{Hide();});
  chosen=preview?0:Input.Target();guide=choosing=chosen==0;
  if(guide){heal.Text=Lang.T("Найти Xbox","Find Xbox");help.Text=Lang.T("К графикам","Show charts");status=Lang.T("Включите режим сопряжения","Enter pairing mode");}
  if(preview)return;
  var menu=new ContextMenuStrip();
  menu.Items.Add(Entry("Выбрать другой Xbox","Select another Xbox",delegate{Open();if(!busy){guide=choosing=true;help.Text=Lang.T("К графикам","Show charts");status=Lang.T("Нажмите «Найти Xbox»","Click Find Xbox");}}));
  menu.Items.Add(Entry("Сброс графиков","Reset charts",delegate{Clear();}));
  menu.Items.Add(Entry("Вылечить геймпад","Repair controller",delegate{Open();SearchPad(true);}));
  menu.Items.Add(Entry("Открыть Entrain","Open Entrain",delegate{Open();}));
  menu.Items.Add("Language / Язык",null,delegate{Open();languages.Show(langButton,0,langButton.Height);});
  menu.Items.Add("Bluetooth",null,delegate{Process.Start("ms-settings:bluetooth");});
  var auto=Entry("Запуск при входе","Start at sign-in",null);
  try{using(var key=Registry.CurrentUser.OpenSubKey(run))auto.Checked=key!=null&&key.GetValue("EntrainMonitor")!=null;}catch(Exception){auto.Enabled=false;}
  auto.Click+=delegate{
   try{using(var key=Registry.CurrentUser.CreateSubKey(run)){
    if(auto.Checked)key.DeleteValue("EntrainMonitor",false);
    else key.SetValue("EntrainMonitor","\""+Application.ExecutablePath+"\" --tray");
    auto.Checked=!auto.Checked;
   }}catch(Exception ex){MessageBox.Show(ex.Message);}
  };
  menu.Items.Add(auto);
  var retry=Entry("Фоновое восстановление HID","Background HID recovery",null);
  try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\EntrainMonitor"))retry.Checked=key==null||Convert.ToInt32(key.GetValue("retry",1))==1;}
  catch(Exception){retry.Checked=false;}
  retry.CheckOnClick=true;
  retry.CheckedChanged+=delegate{try{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\EntrainMonitor"))key.SetValue("retry",retry.Checked?1:0);}
   catch(Exception){MessageBox.Show(this,Lang.T("Изменение действует до выхода из программы.","This change applies until you exit the app."));}};
  menu.Items.Add(retry);
  menu.Items.Add(Entry("Выход","Exit",delegate{quit=true;Close();Application.ExitThread();}));
  tray=new NotifyIcon{Icon=idle,Visible=true,Text=Lang.T("Entrain • Ожидание","Entrain • Waiting"),ContextMenuStrip=menu};
  tray.MouseClick+=delegate(object src,MouseEventArgs e){if(e.Button==MouseButtons.Left)Open();};
  bool smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"--smoke")>=0;
  timer.Tick+=delegate{
   int prev=slot;slot=Input.Read(Math.Max(0,slot),out pad);
   if(prev!=slot){
    link=Lang.T("Обновление…","Refreshing…");
    if(prev>=0){losses++;ThreadPool.QueueUserWorkItem(delegate{Input.Recent();});Input.Log(Lang.T("Потеря XInput через ","XInput lost after ")+(int)(DateTime.UtcNow-online).TotalSeconds+Lang.T(" с"," s"));}
    if(slot>=0){if(!choosing){guide=false;help.Text=Lang.T("Как подключить","How to connect");}Input.Log("XInput "+(slot+1)+Lang.T(" подключён"," connected"));Input.Reset();}
    mask=0;passed=false;refresh=DateTime.MinValue;
    if(slot<0){status=Lang.T("Обрыв XInput • нажмите Home","XInput lost • press Home");retryAt=DateTime.UtcNow.AddSeconds(3);}else online=DateTime.UtcNow;
    Clear();tray.Icon=slot<0?idle:ready;tray.Text=slot<0?Lang.T("Entrain • Ожидание","Entrain • Waiting"):"Entrain • XInput "+(slot+1);
   }
   if(slot<0&&chosen!=0&&!choosing&&!smoke&&retry.Checked&&!busy&&DateTime.UtcNow>=retryAt){
    SearchPad(false);
   }
   Probe();Verify();
   string title=ActionTitle();
   if(heal.Text!=title)heal.Text=title;
   timer.Interval=!Visible?350:slot<0?250:24;
   if(Visible){if(slot>=0)Sample();Invalidate();}
  };
  Input.Log(Lang.T("Старт Entrain 2.0.1","Entrain 2.0.1 started"));timer.Interval=100;timer.Start();
 }
 public void Open(){Show();WindowState=FormWindowState.Normal;Activate();timer.Interval=40;}
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing&&!quit){e.Cancel=true;Hide();return;}
  base.OnFormClosing(e);
 }
 protected override void Dispose(bool disposing){
  if(disposing){languages.Dispose();timer.Dispose();if(tray!=null)tray.Dispose();ready.Dispose();idle.Dispose();}
  base.Dispose(disposing);
 }
 void Sample(){
  for(int i=0;i<2;i++){
   byte v=i==0?pad.LT:pad.RT;traces[i,head]=v;
   if(!seen[i,v]){seen[i,v]=true;counts[i]++;}
  }
  head=(head+1)%220;
 }
 void Clear(){Array.Clear(seen,0,seen.Length);Array.Clear(traces,0,traces.Length);head=counts[0]=counts[1]=0;Invalidate();}
 Button Btn(int x,int y,int w,string s,EventHandler click){
  var b=new Button{Text=s,Bounds=new Rectangle(x,y,w,40),FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=ink,Font=new Font("Segoe UI",10,FontStyle.Bold)};
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Hex(0x31445a);b.Click+=click;Controls.Add(b);return b;
 }
 void TextAt(string s,float x,float y,float size,Color c,bool center=false,bool bold=false){
  using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var br=new SolidBrush(c))
  using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center})
   g.DrawString(s,f,br,x,y,fmt);
 }
 void Box(int x,int y,int w,int h,Color c,int r=14){
  int d=Math.Min(Math.Min(w,h),r*2);if(d<=0)return;
  using(var p=new GraphicsPath())using(var b=new SolidBrush(c)){
   p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();g.FillPath(b,p);
  }
 }
 void Circle(float x,float y,float r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 void Line(float a,float b,float x,float y,Color c,float width=1){using(var pen=new Pen(c,width))g.DrawLine(pen,a,b,x,y);}
 void Key(int x,int y,string text,int bit,int r=17){
  bool hit=pad.Press(bit);Circle(x,y,r+2,hit?mint:Hex(0x46566a));Circle(x,y,r,hit?mint:bg);
  TextAt(text,x,y-1,r<14?13:16,hit?bg:ink,true,true);
 }
 void Stick(int x,int y,short a,short b,int bit,string name){
  float dx=Pad.Axis(a),dy=Pad.Axis(b);
  Circle(x,y,43,Hex(0x566981));Circle(x,y,41,bg);
  Line(x-40,y,x+40,y,panel,2);Line(x,y-40,x,y+40,panel,2);
  float limit=Math.Max(1f,(float)Math.Sqrt(dx*dx+dy*dy));
  float xx=x+dx*25/limit,yy=y-dy*25/limit;
  Circle(xx,yy,17,pad.Press(bit)?mint:blue);Circle(xx,yy,13,pad.Press(bit)?mint:panel);
  TextAt(name,xx,yy,11,pad.Press(bit)?bg:ink,true,true);
 }
 void Arrow(int x,int y,int x2,int y2,Color c){
  using(var pen=new Pen(c,3)){pen.CustomEndCap=new AdjustableArrowCap(5,5);g.DrawLine(pen,x,y,x2,y2);}
 }
 void Controller(){
  Box(30,100,540,460,panel);
  TextAt(Lang.T("КОНТРОЛЛЕР","CONTROLLER"),54,130,13,muted,false,true);
  TextAt(xbox?"XBOX":"ENTRAIN",475,130,13,mint,false,true);
  Box(207,151,186,37,bg);Box(288,161,49,16,muted,8);Box(292,165,41,8,panel,4);
  Circle(256,169,9,orange);Circle(256,169,5,bg);
  TextAt("USB-C",361,169,12,muted,true,true);
  TextAt("SYNC",139,169,15,orange,true,true);
  Arrow(166,169,240,169,orange);
  if(guide){Circle(89,169,15,orange);TextAt("2",89,168,16,bg,true,true);}
  Box(125,201,96,36,pad.Press(256)?mint:Hex(0x46566a));
  Box(379,201,96,36,pad.Press(512)?mint:Hex(0x46566a));
  TextAt("LB",173,216,13,pad.Press(256)?bg:ink,true,true);TextAt("RB",427,216,13,pad.Press(512)?bg:ink,true,true);
  using(var p=new GraphicsPath())using(var b=new SolidBrush(Hex(0x303f54))){
   p.AddBezier(300,238,215,238,185,198,130,250);
   p.AddBezier(130,250,86,294,46,455,96,473);
   p.AddBezier(96,473,150,501,158,405,205,405);
   p.AddLine(205,405,395,405);
   p.AddBezier(395,405,442,405,450,501,504,473);
   p.AddBezier(504,473,554,455,514,294,470,250);
   p.AddBezier(470,250,415,198,385,238,300,238);g.FillPath(b,p);
  }
  Circle(300,264,17,orange);Circle(300,264,14,bg);
  TextAt("⌂",300,261,23,orange,true,true);TextAt("HOME",300,212,12,orange,true,true);Line(300,222,300,245,orange);
  Key(264,296,"−",32,12);Key(336,296,"+",16,12);
  Stick(172,297,pad.LX,pad.LY,64,"L3");Stick(360,361,pad.RX,pad.RY,128,"R3");
  Key(239,337,"↑",1,12);Key(239,389,"↓",2,12);Key(213,363,"←",4,12);Key(265,363,"→",8,12);
  Key(435,257,xbox?"Y":"X",32768);Key(476,298,xbox?"B":"A",8192);
  Key(435,339,xbox?"A":"B",4096);if(guide)Circle(394,298,23,mint);
  Key(394,298,xbox?"X":"Y",16384);
  if(guide){
   Circle(318,341,15,mint);TextAt("1",318,340,16,bg,true,true);Arrow(332,332,371,308,mint);
   TextAt(Lang.T("ЛЕВАЯ КНОПКА","LEFT FACE BUTTON"),300,441,14,mint,true,true);
   TextAt(xbox?Lang.T("X  •  раскладка Xbox","X  •  Xbox layout"):Lang.T("Y  •  раскладка Entrain","Y  •  Entrain layout"),300,466,16,ink,true);
   TextAt(Lang.T("Включите Bluetooth в Windows до начала поиска","Turn on Bluetooth in Windows before searching"),300,523,15,muted,true);
   return;
  }
  TextAt("LX    "+Pad.Axis(pad.LX).ToString("0.00")+"      LY    "+Pad.Axis(pad.LY).ToString("0.00"),155,526,15,blue,true,true);
  TextAt("RX    "+Pad.Axis(pad.RX).ToString("0.00")+"      RY    "+Pad.Axis(pad.RY).ToString("0.00"),430,526,15,blue,true,true);
  TextAt(Lang.T("HOME и SYNC","HOME and SYNC"),300,449,13,orange,true,true);TextAt(Lang.T("показаны для справки","Shown for reference"),300,468,13,muted,true);
 }
 void Chart(int i,int y,Color color){
  int value=i==0?pad.LT:pad.RT;
  Box(588,y,342,221,panel);
  TextAt(i==0?Lang.T("LT    Левый курок","LT    Left trigger"):Lang.T("RT    Правый курок","RT    Right trigger"),610,y+30,17,ink,false,true);
  TextAt((value*100/255)+"%",873,y+30,22,color,true,true);
  Box(612,y+58,294,8,bg);Box(612,y+58,294*value/255,8,color);
  for(int n=0;n<5;n++)Line(612,y+86+n*21,906,y+86+n*21,Hex(0x334155));
  PointF[] pts=new PointF[220];
  for(int j=0;j<220;j++)pts[j]=new PointF(612+294*j/219f,y+170-84*traces[i,(j+head)%220]/255f);
  using(var pen=new Pen(color,2))g.DrawLines(pen,pts);
  TextAt(value+" / 255",610,y+194,14,muted);
  TextAt(Lang.T("Уровней за тест    ","Levels sampled    ")+counts[i],745,y+194,14,muted);
 }
 protected override void OnPaint(PaintEventArgs e){
  g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  TextAt("Entrain",28,46,34,ink,false,true);

  TextAt(link,303,49,15,blue,false,true);
  Box(540,27,390,43,panel);Circle(562,49,6,slot<0?orange:mint);
  TextAt(Lang.T("Тестов пройдено   ","Tests passed   ")+cycles+Lang.T("      /      Потерь XInput   ","      /      XInput drops   ")+losses,32,81,13,muted);
  if(slot>=0&&!choosing){
   var missing=new System.Collections.Generic.List<string>();
   if((mask&1)==0)missing.Add("LT"); if((mask&2)==0)missing.Add("RT");
   if((mask&4)==0)missing.Add(Lang.T("левый стик","left stick")); if((mask&8)==0)missing.Add(Lang.T("правый стик","right stick"));
   string todo=" "+String.Join(", ",missing);
   TextAt(passed?Lang.T("Тест пройден","Test passed"):link==Lang.T("Несколько XInput","Multiple controllers")?Lang.T("Оставьте один геймпад","Keep one controller connected"):mask==15?Lang.T("Ввод есть • проверка связи 35 с","Input detected • 35 s connection test"):Lang.T("Проверьте","Check")+todo,546,81,14,passed?mint:blue,false,true);
  }
  TextAt(demo&&!guide?Lang.T("Демонстрация  •  XInput","Demo  •  XInput"):working||choosing||slot<0?status:"XInput "+(slot+1)+"   •   "+(int)(DateTime.UtcNow-online).TotalSeconds+Lang.T(" с"," s"),580,48,16,ink,false,true);
  Controller();
  if(!guide){Chart(0,100,blue);Chart(1,339,mint);}
  else{
   Box(588,100,342,460,panel);
   string[] lines={Lang.T("01    Удерживайте левую","01    Hold the left face button"),Lang.T("Выключите геймпад. В группе справа","Turn off the controller. In the group"),Lang.T("зажмите левую кнопку — Y или X.","on the right, hold the left button (Y or X)."),Lang.T("02    Добавьте SYNC","02    Hold SYNC as well"),Lang.T("Держите обе кнопки 2 секунды.","Hold both buttons for two seconds."),Lang.T("SYNC находится слева от USB-C.","SYNC is to the left of the USB-C port."),Lang.T("Часто мигает? Отпустите обе.","Release both when the light flashes fast."),Lang.T("03    Подключитесь","03    Connect"),choosing?Lang.T("Нажмите «Найти Xbox» внизу.","Click Find Xbox below."):Lang.T("Нажмите «Вылечить» при обрыве.","Click Repair if the connection drops."),Lang.T("Подтвердите Xbox Wireless Controller.","Confirm Xbox Wireless Controller."),Lang.T("04    Проверьте ввод","04    Check input"),Lang.T("Двигайте стиками, нажмите LT и RT.","Move both sticks and press LT and RT."),Lang.T("В следующий раз нажмите Home.","Next time, briefly press Home.")};
   for(int i=0;i<lines.Length;i++){bool h=lines[i].StartsWith("0");TextAt(lines[i],606,130+i*33,h?17:15,h?(i==3?orange:mint):ink,false,h);}
  }
 }
 public void Preview(string file,bool instructions,bool layout){
  link=Lang.T("BT есть   HID есть","BT linked   HID on");slot=0;pad.Keys=4096|256;pad.LX=-21000;pad.RY=19000;
  for(int i=0;i<220;i++){
   pad.LT=(byte)(116+93*Math.Sin(i*.052)+15*Math.Sin(i*.15));
   pad.RT=(byte)(215*Math.Pow(Math.Sin(i*.034),2));Sample();
  }
  guide=choosing=instructions;xbox=layout;
  if(instructions){pad=new Pad();slot=-1;link=Lang.T("Выберите геймпад","Select a controller");if(layout)labels.Text=Lang.T("Надписи  •  Xbox","Labels  •  Xbox");}
  else{heal.Text=Lang.T("Начать тест","Start test");help.Text=Lang.T("Как подключить","How to connect");}
  using(var b=new Bitmap(960,646))using(var canvas=Graphics.FromImage(b)){
   canvas.Clear(bg);OnPaint(new PaintEventArgs(canvas,ClientRectangle));
   foreach(Button btn in Controls){
    Box(btn.Left,btn.Top,btn.Width,btn.Height,btn.BackColor,1);
    TextAt(btn.Text,btn.Left+btn.Width/2,btn.Top+20,14,btn.ForeColor,true,true);
   }
   b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
  }
 }
 [STAThread] static void Main(string[] args){
  Lang.Load();
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==3&&args[0]=="--render"){
   Lang.Use(args[1],false);
   using(var f=new MonitorForm(true))f.Preview(args[2],!args[2].Contains("preview"),args[2].Contains("xbox"));return;
  }
  if(args.Length==2&&(args[0]=="--preview"||args[0]=="--guide"||args[0]=="--xbox")){Lang.Use("ru",false);using(var f=new MonitorForm(true))f.Preview(args[1],args[0]!="--preview",args[0]=="--xbox");return;}
  if(Array.IndexOf(args,"--test")>=0){
   if(Lang.Resolve("auto","ru")||!Lang.Resolve("auto","en")||!Lang.Resolve("auto","de")||!Lang.Resolve("en","ru")||Lang.Resolve("ru","en"))Environment.Exit(4);
   using(var f=new MonitorForm(true)){
    f.SetLang("en",false);if(f.heal.Text!="Find Xbox"||f.logButton.Text!="Log")Environment.Exit(5);
    f.SetLang("ru",false);if(f.heal.Text!="Найти Xbox"||f.logButton.Text!="Журнал")Environment.Exit(6);
   }
   if(Marshal.SizeOf(typeof(Pad))!=16||Pad.Axis(short.MinValue)!=-1||Pad.Axis(short.MaxValue)!=1||!(new Pad{Keys=4096}).Press(4096))Environment.Exit(1);
   if(!Input.Eligible("Xbox Wireless Controller",false,true)||Input.Eligible("Gamepad",true,true)||Input.Eligible("Xbox Wireless Controller",false,false)||Input.Eligible("Pro Controller",false,true))Environment.Exit(3);
   Pad v;Input.Read(0,out v);return;
  }
  if(Array.IndexOf(args,"--probe")>=0){Pad p;Console.WriteLine(Input.Link()+" • XInput "+Input.Read(0,out p));return;}
  bool first;
  using(var mutex=new Mutex(true,@"Local\EntrainOpenMonitor",out first))
  using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\EntrainOpenShow")){
   bool silent=Array.IndexOf(args,"--tray")>=0;
   if(!first){if(!silent)signal.Set();return;}
   using(var form=new MonitorForm(false)){
    var handle=form.Handle;
    var wait=ThreadPool.RegisterWaitForSingleObject(signal,delegate(object o,bool timeout){if(!form.IsDisposed)form.BeginInvoke((Action)form.Open);},null,-1,false);
    if(Array.IndexOf(args,"--smoke")>=0){
     var check=new System.Windows.Forms.Timer{Interval=1450};
     check.Tick+=delegate{
      check.Stop();
      if(!form.tray.Visible||(form.chosen==0&&(!form.guide||form.heal.Text!=Lang.T("Найти Xbox","Find Xbox"))))Environment.Exit(2);
      Console.WriteLine(form.tray.Text);
      form.quit=true;form.Close();Application.ExitThread();
     };
     check.Start();
    }
    if(!silent)form.Open();
    Application.Run();wait.Unregister(null);
   }
  }
 }
}
}
