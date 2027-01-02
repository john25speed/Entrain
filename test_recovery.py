"""Run from the repo root with Python 3.9+ on Windows. No Bluetooth or registry writes."""
from pathlib import Path
import subprocess,os
src=Path("App.cs").read_text(encoding="utf-8-sig")
def between(a,b):
    return src[src.index(a):src.index(b,src.index(a))]
mock=r"""
using System;
using System.Runtime.InteropServices;
class Lang { public static string T(string ru,string en){return en;} }
class Test {
 struct Device{public int Size,Connected,Authenticated;public string Name; public ulong Address;}
 struct Search{public int Size,Auth,Connected,Saved,Unknown,Scan,Duration;}
 static ulong saved;
 static int installed,sets,pairs,dels,auth,bt,idx;
 static bool live,fresh=true,radio=true;
 static string[] names={"Gamepad","Xbox Wireless Controller"};
 static ulong Target(){return saved;}
 static void Log(string t){} static void History(ulong x){}
 static bool Find(ulong pin,bool scan,out Device d){ d=new Device{Authenticated=auth,Connected=bt,Address=pin};return true;}
 static int Hid(ref Device d){return installed;}
 static bool Live(){return live;} static bool WaitPad(int t){return live;}
 static bool Fresh(Device d){return fresh;}
 static bool HasRadio(){return radio;}
 static int hid;
 static int BluetoothSetServiceState(IntPtr i,ref Device d,ref int g,int k){sets++;return 87;}
 static int BluetoothRemoveDevice(ref ulong addr){dels++;auth=0;return 0;}
 static int BluetoothAuthenticateDeviceEx(IntPtr a,IntPtr b,ref Device d,IntPtr c,int k){pairs++;return 0;}
 static void Set(ref Device d){d.Name=names[idx];d.Address=(ulong)(idx+1);d.Authenticated=auth;d.Connected=bt;}
 static IntPtr BluetoothFindFirstDevice(ref Search s,ref Device d){idx=0;Set(ref d);return new IntPtr(1);}
 static bool BluetoothFindNextDevice(IntPtr h,ref Device d){if(++idx>=names.Length)return false;Set(ref d);return true;}
 static void BluetoothFindDeviceClose(IntPtr h){}
 static int checks;
 static void Check(bool manual,bool consent,int n,int p,int r){
  sets=pairs=dels=0;Reset();Diagnose(manual,q=>consent,q=>{});checks++;
  if(sets!=n||pairs!=p||dels!=r)throw new Exception("case "+checks);
 }
 static void Main(){
  radio=false;Check(true,true,0,0,0);radio=true;
  Check(false,true,0,0,0);Check(true,false,0,0,0);
  fresh=false;Check(true,true,0,0,0);fresh=true;
  Check(true,true,1,1,0);if(saved!=2)throw new Exception("Wrong device");
  saved=0;names=new[]{"Xbox Wireless Controller","Xbox Wireless Controller"};
  int asks=0;Choose(q=>++asks==2,q=>{});if(saved!=2||asks!=2)throw new Exception("Choice");
  auth=1;installed=1;Check(false,true,0,0,0);
  bt=1;Check(false,true,1,0,0);
  live=true;Check(true,true,0,0,0);
  live=false;installed=0;Check(true,false,1,0,0);
  fresh=false;Check(true,true,1,0,0);
  fresh=true;Check(true,true,2,1,1);
  Check(false,true,0,0,0);Check(true,true,1,1,0);
  Console.WriteLine((checks+1)+" simulations passed");
 }
"""
logic=between(" public static bool Eligible"," [DllImport")+between(" public static string Choose"," static bool Find(")+between(" static DateTime next="," public static string Link()")
logic=logic.replace("Thread.Sleep","System.Threading.Thread.Sleep").replace('SaveTarget(id);','saved=pad.Address;')
assert "Registry." not in logic and "DllImport" not in logic
p=Path("build")
p.mkdir(exist_ok=True)
(p/"Tests.cs").write_text(mock+logic+"}",encoding="utf-8-sig")
subprocess.run([os.environ["WINDIR"]+r"\Microsoft.NET\Framework64\v4.0.30319\csc.exe","/nologo","Tests.cs"],cwd=p,check=True)
subprocess.run([str((p/"Tests.exe").resolve())],cwd=p,check=True)
