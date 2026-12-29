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
[assembly:AssemblyVersion("1.0.0.0")]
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
static class Input {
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
 public static void Retry(){
  var s=new Search{Size=Marshal.SizeOf(typeof(Search)),Auth=1,Connected=1};
  var d=new Device{Size=Marshal.SizeOf(typeof(Device))};
  var h=BluetoothFindFirstDevice(ref s,ref d);
  if(h==IntPtr.Zero)return;
  try {
   Device target=new Device();int count=0;
   do {
    if(d.Authenticated!=0 && (d.Name=="Xbox Wireless Controller"||d.Name=="Entrain")){
     if(d.Connected!=0)return;
     target=d;count++;
    }
   }while(BluetoothFindNextDevice(h,ref d));
   if(count==1){
    Guid hid=new Guid("00001124-0000-1000-8000-00805f9b34fb");
    BluetoothSetServiceState(IntPtr.Zero,ref target,ref hid,1);
   }
  }finally{BluetoothFindDeviceClose(h);}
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
 Button labels,help;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 DateTime retryAt;volatile bool busy;
 public MonitorForm(bool preview){
  demo=preview;Text="Entrain    /    Gamepad Monitor";BackColor=bg;ForeColor=ink;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(960,646);DoubleBuffered=true;
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  ready=new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("on"));
  idle=new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("off"));Icon=ready;
  labels=Btn(30,580,207,"Надписи  •  Entrain",delegate{xbox=!xbox;labels.Text=xbox?"Надписи  •  Xbox":"Надписи  •  Entrain";Invalidate();});
  help=Btn(246,580,200,"Как подключить",delegate{guide=!guide;help.Text=guide?"Вернуться к тесту":"Как подключить";Invalidate();});
  Btn(455,580,157,"Bluetooth",delegate{Process.Start("ms-settings:bluetooth");});
  Btn(621,580,160,"Сброс графиков",delegate{Clear();});
  Btn(790,580,140,"В трей",delegate{Hide();});
  if(preview)return;
  var menu=new ContextMenuStrip();
  menu.Items.Add("Открыть Entrain",null,delegate{Open();});
  menu.Items.Add("Bluetooth",null,delegate{Process.Start("ms-settings:bluetooth");});
  var auto=new ToolStripMenuItem("Запуск при входе");
  using(var key=Registry.CurrentUser.OpenSubKey(run))auto.Checked=key!=null&&key.GetValue("EntrainMonitor")!=null;
  auto.Click+=delegate{
   try{using(var key=Registry.CurrentUser.CreateSubKey(run)){
    if(auto.Checked)key.DeleteValue("EntrainMonitor",false);
    else key.SetValue("EntrainMonitor","\""+Application.ExecutablePath+"\" --tray");
    auto.Checked=!auto.Checked;
   }}catch(Exception ex){MessageBox.Show(ex.Message);}
  };
  menu.Items.Add(auto);
  var retry=new ToolStripMenuItem("Повторно включать Bluetooth HID");
  using(var key=Registry.CurrentUser.CreateSubKey(@"Software\EntrainMonitor"))retry.Checked=Convert.ToInt32(key.GetValue("retry",0))==1;
  retry.CheckOnClick=true;
  retry.CheckedChanged+=delegate{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\EntrainMonitor"))key.SetValue("retry",retry.Checked?1:0);};
  menu.Items.Add(retry);
  menu.Items.Add("Выход",null,delegate{quit=true;Close();Application.ExitThread();});
  tray=new NotifyIcon{Icon=idle,Visible=true,Text="Entrain • Ожидание",ContextMenuStrip=menu};
  tray.MouseClick+=delegate(object src,MouseEventArgs e){if(e.Button==MouseButtons.Left)Open();};
  timer.Tick+=delegate{
   int prev=slot;slot=Input.Read(Math.Max(0,slot),out pad);
   if(prev!=slot){
    Clear();tray.Icon=slot<0?idle:ready;tray.Text=slot<0?"Entrain • Ожидание":"Entrain • XInput "+(slot+1);
   }
   if(slot<0&&retry.Checked&&!busy&&DateTime.UtcNow>=retryAt){
    busy=true;retryAt=DateTime.UtcNow.AddSeconds(30);
    ThreadPool.QueueUserWorkItem(delegate{try{Input.Retry();}catch(ExternalException){}finally{busy=false;}});
   }
   timer.Interval=!Visible?1000:slot<0?450:24;
   if(Visible){if(slot>=0)Sample();Invalidate();}
  };
  timer.Interval=100;timer.Start();
 }
 public void Open(){Show();WindowState=FormWindowState.Normal;Activate();timer.Interval=40;}
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing&&!quit){e.Cancel=true;Hide();return;}
  base.OnFormClosing(e);
 }
 protected override void Dispose(bool disposing){
  if(disposing){timer.Dispose();if(tray!=null)tray.Dispose();ready.Dispose();idle.Dispose();}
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
 void Controller(){
  Box(30,100,540,460,panel);
  TextAt("КОНТРОЛЛЕР",54,130,13,muted,false,true);
  TextAt(xbox?"XBOX":"ENTRAIN",475,130,13,mint,false,true);
  Box(215,155,170,28,bg);Box(272,163,43,11,muted);
  Circle(330,169,6,orange);Line(338,169,366,169,orange);
  TextAt("SYNC",371,168,13,orange,false,true);
  TextAt("USB-C",229,168,11,muted);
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
  Key(435,339,xbox?"A":"B",4096);Key(394,298,xbox?"X":"Y",16384);
  TextAt("LX    "+Pad.Axis(pad.LX).ToString("0.00")+"      LY    "+Pad.Axis(pad.LY).ToString("0.00"),155,526,15,blue,true,true);
  TextAt("RX    "+Pad.Axis(pad.RX).ToString("0.00")+"      RY    "+Pad.Axis(pad.RY).ToString("0.00"),430,526,15,blue,true,true);
  TextAt("HOME и SYNC",300,449,13,orange,true,true);TextAt("показаны для справки",300,468,13,muted,true);
 }
 void Chart(int i,int y,Color color){
  int value=i==0?pad.LT:pad.RT;
  Box(588,y,342,221,panel);
  TextAt(i==0?"LT    Левый курок":"RT    Правый курок",610,y+30,17,ink,false,true);
  TextAt((value*100/255)+"%",873,y+30,22,color,true,true);
  Box(612,y+58,294,8,bg);Box(612,y+58,294*value/255,8,color);
  for(int n=0;n<5;n++)Line(612,y+86+n*21,906,y+86+n*21,Hex(0x334155));
  PointF[] pts=new PointF[220];
  for(int j=0;j<220;j++)pts[j]=new PointF(612+294*j/219f,y+170-84*traces[i,(j+head)%220]/255f);
  using(var pen=new Pen(color,2))g.DrawLines(pen,pts);
  TextAt(value+" / 255",610,y+194,14,muted);
  TextAt("Уровней за тест    "+counts[i],745,y+194,14,muted);
 }
 protected override void OnPaint(PaintEventArgs e){
  g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  TextAt("Entrain",28,46,34,ink,false,true);
  TextAt("MONITOR    /    1.0",172,51,13,muted,false,true);
  Box(610,27,320,43,panel);Circle(632,49,6,slot<0?orange:mint);
  TextAt(demo?"Демонстрация  •  XInput":slot<0?"Ожидание  •  нажмите Home":"Подключён  •  XInput "+(slot+1),650,48,16,ink,false,true);
  Controller();
  if(!guide){Chart(0,100,blue);Chart(1,339,mint);}
  else{
   Box(588,100,342,460,panel);
   string[] lines={"01    Включите Bluetooth","Нажмите кнопку Bluetooth внизу.","Выберите «Добавить устройство».","02    Зажмите SYNC + X","На выключенном геймпаде держите","две секунды до частого мигания.","X на корпусе Entrain находится сверху.","03    Выберите устройство","Найдите Xbox Wireless Controller.","После подключения проверьте курки.","04    Повторный запуск","Коротко нажмите Home. Подождите,","пока индикатор станет зелёным."};
   for(int i=0;i<lines.Length;i++){bool h=lines[i].StartsWith("0");TextAt(lines[i],606,134+i*32, h?17:15,h?mint:ink,false,h);}
  }
 }
 public void Preview(string file){
  slot=0;pad.Keys=4096|256;pad.LX=-21000;pad.RY=19000;
  for(int i=0;i<220;i++){
   pad.LT=(byte)(116+93*Math.Sin(i*.052)+15*Math.Sin(i*.15));
   pad.RT=(byte)(215*Math.Pow(Math.Sin(i*.034),2));Sample();
  }
  using(var b=new Bitmap(960,646))using(var canvas=Graphics.FromImage(b)){
   canvas.Clear(bg);OnPaint(new PaintEventArgs(canvas,ClientRectangle));
   foreach(Button btn in Controls){
    Box(btn.Left,btn.Top,btn.Width,btn.Height,panel,1);
    TextAt(btn.Text,btn.Left+btn.Width/2,btn.Top+20,14,ink,true,true);
   }
   b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
  }
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==2&&args[0]=="--preview"){using(var f=new MonitorForm(true))f.Preview(args[1]);return;}
  if(Array.IndexOf(args,"--test")>=0){
   if(Marshal.SizeOf(typeof(Pad))!=16||Pad.Axis(short.MinValue)!=-1||Pad.Axis(short.MaxValue)!=1||!(new Pad{Keys=4096}).Press(4096))Environment.Exit(1);
   Pad v;Input.Read(0,out v);return;
  }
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
      if(!form.tray.Visible)Environment.Exit(2);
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
