using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Win32;

class B251 : Form {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w,IntPtr dc);
 [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,int op);
 [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct DD {
  public int size;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string desc;
  public int flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string name,int i,ref DD dev,int flags);
 static bool IsTarget(Screen s){
  DD d=new DD();d.size=Marshal.SizeOf(d);
  return EnumDisplayDevices(s.DeviceName,0,ref d,0)&&d.id!=null&&d.id.IndexOf(@"MONITOR\RTK01BF\",StringComparison.OrdinalIgnoreCase)==0;
 }
 const int W=320,H=180;
 Bitmap bmp=new Bitmap(W,H,PixelFormat.Format32bppRgb);
 byte[] prev=new byte[W*H*4],cur=new byte[W*H*4];
 ComboBox screens=new ComboBox(),ports=new ComboBox();
 NumericUpDown delay=new NumericUpDown(),threshold=new NumericUpDown();
 CheckBox anti=new CheckBox();
 Button start=new Button(),test=new Button();
 Label state=new Label();
 Timer tick=new Timer();
 SerialPort port;
 Stopwatch time=new Stopwatch();
 long motion,last,nextSample;
 Point previousPointer;
 static bool PointerMoved(Rectangle screen,Point before,Point after){
  return before!=after && (screen.Contains(before)||screen.Contains(after));
 }
 static bool TestPointer(){
  Rectangle screen=new Rectangle(-1800,-1225,1800,3200);
  Point a=new Point(-10,-200),b=new Point(-9,-200),c=new Point(20,50);
  return PointerMoved(screen,a,b)&&PointerMoved(screen,c,a)&&PointerMoved(screen,a,c)
   && !PointerMoved(screen,b,b)&& !PointerMoved(screen,c,new Point(21,50));
 }
 int mode;
 Screen[] monitors=Screen.AllScreens;
 Rectangle area;
 static byte[] Packet(int m){return new byte[]{160,176,162,2,(byte)m,(byte)(160^m)};}
 static bool Changed(byte[] a,byte[] b,int limit){
  for(int i=0;i<a.Length;i+=4)
   if(Math.Abs(a[i]-b[i])+Math.Abs(a[i+1]-b[i+1])+Math.Abs(a[i+2]-b[i+2])>=36 && --limit<=0)return true;
  return false;
 }

 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode,Pack=1)]
 struct Physical {
  public IntPtr handle;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string description;
 }
 [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h,out uint count);
 [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h,uint count,[Out] Physical[] monitors);
 [DllImport("dxva2.dll",SetLastError=true)] static extern bool DestroyPhysicalMonitor(IntPtr handle);
 [DllImport("dxva2.dll",SetLastError=true)] static extern bool SetVCPFeature(IntPtr handle,byte code,uint value);
 readonly CheckBox powerOff=new CheckBox();
 readonly Label powerHint=new Label();
 bool configured;
 [ThreadStatic] static string displayResult;
 readonly Button powerNow=new Button();
 readonly Button powerOnNow=new Button();
 const uint PowerOn=0x01,PowerOff=0x04;
 Func<string,uint,bool> sendPower;
 uint manualValue;
 int wakeAttempts;
 void StartupWake(){
  if(wakeAttempts<=0||quitting)return;
  wakeAttempts--;
  try{
   Screen[] current=Screen.AllScreens;
   int index=Array.FindIndex(current,IsTarget);
   if(index>=0 && SendPowerTo(current,index,"startup",PowerOn)){wakeAttempts=0;return;}
   if(index<0 && wakeAttempts==15)LogPower("startup",PowerOn,"waiting for DS-DP");
  }catch(Exception ex){LogPower("startup",PowerOn,ex.Message);}
  if(wakeAttempts==0)LogPower("startup",PowerOn,"wake timed out");
 }
 void ManualPower(uint value){
  wakeAttempts=0;
  if(quitting||sendPower==null)return;
  powerOnNow.Enabled=powerNow.Enabled=false;
  try{manualValue=value;manualResult=sendPower("manual",value);UpdatePowerHint();}
  finally{powerOnNow.Enabled=powerNow.Enabled=true;}
 }
 bool? manualResult;
 void UpdatePowerHint(){
  if(!manualResult.HasValue)powerHint.Text=L("DS-DP のみ。ボタンは終了時設定に関係なく有効です。","DS-DP only. Both buttons work even if the box is unchecked.");
  else if(manualResult.Value && manualValue==PowerOn)powerHint.Text=L("電源オン命令を送信しました。","Power-on command sent.");
  else if(manualResult.Value)powerHint.Text=L("電源オフ命令を送信しました。","Power-off command sent.");
  else powerHint.Text=L("送信できません。DS-DP の選択と接続を確認してください。","Could not send. Check the DS-DP selection and connection.");
 }
 static string PowerFile { get{return System.IO.Path.ChangeExtension(pref,"power");} }
 bool WithDisplay(Func<IntPtr,bool> action){
  return WithDisplay(monitors,screens.SelectedIndex,action);
 }
 static bool WithDisplay(Screen[] monitors,int index,Func<IntPtr,bool> action){
  displayResult="skipped: no unique DS-DP selected";
  if(index<0 || !IsTarget(monitors[index]) || Array.FindAll(Screen.AllScreens,IsTarget).Length!=1)return false;
  Rectangle r=monitors[index].Bounds;
  Point center=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
  displayResult="skipped: display layout changed";
  if(Screen.FromPoint(center).DeviceName!=monitors[index].DeviceName)return false;
  IntPtr h=MonitorFromPoint(center,0);
  uint count;
  if(h==IntPtr.Zero){displayResult="MonitorFromPoint failed";return false;}
  if(!GetNumberOfPhysicalMonitorsFromHMONITOR(h,out count)){displayResult="GetNumber failed "+Marshal.GetLastWin32Error();return false;}
  if(count!=1){displayResult="skipped: physical count="+count;return false;}
  Physical[] physical=new Physical[1];
  if(!GetPhysicalMonitorsFromHMONITOR(h,1,physical)){displayResult="GetPhysical failed "+Marshal.GetLastWin32Error();return false;}
  try{return action(physical[0].handle);}
  finally{DestroyPhysicalMonitor(physical[0].handle);}
 }
 readonly Timer syncPower=new Timer();
 static void SavePowerSetting(bool enabled){
  System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PowerFile));
  using(var file=new System.IO.FileStream(PowerFile,System.IO.FileMode.Create,System.IO.FileAccess.Write,System.IO.FileShare.None)){
   byte[] bytes=System.Text.Encoding.ASCII.GetBytes(enabled?"on":"off");
   file.Write(bytes,0,bytes.Length);
  }
 }
 bool ReadPowerSetting(){
  try{
   string value=System.IO.File.ReadAllText(PowerFile).Trim();
   if(value!="on" && value!="off")return false;
   configured=value=="on";
  }catch(System.IO.FileNotFoundException){configured=false;}
   catch(System.IO.DirectoryNotFoundException){configured=false;}
   catch{return false;}
  powerOff.Checked=configured;
  return true;
 }
 void EnableExitPower(){
  ReadPowerSetting();
  sendPower=SendPower;
  powerOff.CheckedChanged+=delegate{
   if(configured==powerOff.Checked)return;
   try{SavePowerSetting(powerOff.Checked);configured=powerOff.Checked;}
   catch{
    powerOff.Checked=configured;
    MessageBox.Show(L("電源設定を保存できませんでした。","Could not save the power setting."));
   }
  };
  syncPower.Interval=1000;
  syncPower.Tick+=delegate{ReadPowerSetting();};
  syncPower.Start();
 }
 static int RunCommand(string arg,Func<string,uint,bool> power,Action<bool> save){
  switch(arg){
   case "--power-on":return power("cli",PowerOn)?0:1;
   case "--power-off":return power("cli",PowerOff)?0:1;
   case "--enable-power-off-on-exit":save(true);return 0;
   case "--disable-power-off-on-exit":save(false);return 0;
   default:return 2;
  }
 }
 static bool TestCommands(){
  string events="";
  Func<string,uint,bool> send=delegate(string src,uint value){events+=src+value;return value==1;};
  Action<bool> save=delegate(bool value){events+=value?"Y":"N";};
  return RunCommand("--power-on",send,save)==0 && RunCommand("--power-off",send,save)==1
   && RunCommand("--enable-power-off-on-exit",send,save)==0
   && RunCommand("--disable-power-off-on-exit",send,save)==0
   && RunCommand("--bad",send,save)==2 && events=="cli1cli4YN";
 }
 static void LogPower(string source,uint value,string result){
  try{
   System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(pref));
   System.IO.File.AppendAllText(System.IO.Path.ChangeExtension(pref,"shutdown.log"),
    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" "+source+" D6="+value.ToString("X2")+" "+result+Environment.NewLine);
  }catch{}
 }
 bool SendPower(string source,uint value){
  return SendPowerTo(monitors,screens.SelectedIndex,source,value);
 }
 static bool SendPowerTo(Screen[] targets,int selected,string source,uint value){
  LogPower(source,value,"starting");
  try{
   bool sent=WithDisplay(targets,selected,delegate(IntPtr h){
    bool ok=SetVCPFeature(h,0xD6,value);
    displayResult=ok?"SetVCPFeature succeeded":"SetVCPFeature failed error="+Marshal.GetLastWin32Error();
    return ok;
   });
   LogPower(source,value,displayResult);return sent;
  }catch(Exception ex){LogPower(source,value,ex.GetType().Name+" "+ex.Message);return false;}
 }
 void QuitFromTray(){
  if(quitting)return;
  quitting=true;
  tick.Stop();
  if(syncPower.Enabled && !ReadPowerSetting())configured=false;
  if(configured && sendPower!=null)sendPower("tray-exit",PowerOff);
  Close();
 }
 static bool UniquePair(int displays,int portsFound){
  return displays==1 && portsFound==1;
 }
 void StartOnLaunch(bool live){
  if(!start.Enabled||tick.Enabled)return;
  int count=Array.FindAll(monitors,IsTarget).Length;
  if(!UniquePair(count,ports.Items.Count)){
   if(count==0)Status("B251 の接続を待っています（2秒ごとに再検出）。","Waiting for B251. Checking every 2 seconds.");
   else if(ports.Items.Count==0)
    Status("USB 接続を待っています（2秒ごとに再検出）。","Waiting for USB. Checking every 2 seconds.");
   else
    Status("待機中 / 対象画面とポートを確認して手動で開始してください。","Idle / Verify the display and port, then start manually.");
   return;
  }
  screens.SelectedIndex=Array.FindIndex(monitors,IsTarget);
  ports.SelectedIndex=0;
  Begin(live);
 }
 static int Decide(long idle,int wait,bool antiShake){return idle>=wait?2:(antiShake?131:3);}
 readonly CheckBox shutdownOff=new CheckBox();
 ShutdownWatcher watcher;
 void StartWatcher(){
  string file=System.IO.Path.ChangeExtension(pref,"shutdown-click");
  try{shutdownOff.Checked=System.IO.File.ReadAllText(file).Trim()!="off";}catch{shutdownOff.Checked=true;}
  watcher=new ShutdownWatcher(this);
  watcher.Enabled=shutdownOff.Checked;LogPower("watcher",PowerOff,watcher.Enabled?"enabled":"disabled");
  shutdownOff.CheckedChanged+=delegate{
   watcher.Enabled=shutdownOff.Checked;LogPower("watcher",PowerOff,watcher.Enabled?"enabled":"disabled");
   try{
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
    System.IO.File.WriteAllText(file,shutdownOff.Checked?"on":"off");
   }catch{MessageBox.Show(L("設定を保存できませんでした。","Could not save the setting."));}
  };
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x11 && watcher!=null && m.LParam==IntPtr.Zero)watcher.SessionEnding();
  base.WndProc(ref m);
 }
 sealed class ShutdownWatcher : IDisposable {
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
  long lastHover=-5000;
  bool inside,wasDown;
  readonly Timer sample=new Timer();
  void Sample(){
   if(!enabled||done||current==null)return;
   Point p;
   bool over=GetPhysicalCursorPos(out p)&&bounds.Contains(p)&&PidAt(p)==targetPid;
   bool down=(GetAsyncKeyState(1)&0x8000)!=0;
   if(over){
    lastHover=clock.ElapsedMilliseconds;
    if(!inside)LogPower("watcher",PowerOff,"Shut down hover");
    if(down&&!wasDown&&clock.ElapsedMilliseconds-seen<300)Dispatch("poll");
   }else if(PidAt(p)==targetPid)lastHover=-5000;
   inside=over;wasDown=down;
  }
  static bool Fallback(bool active,long age,long since){
   return active&&age>=0&&age<900&&since>=3000;
  }
  public void SessionEnding(){
   long now=clock.ElapsedMilliseconds;
   if(Fallback(enabled&&!done,now-lastHover,now-lastClick))Dispatch("session-after-hover");
   else if(enabled)LogPower("watcher",PowerOff,"session, hover age ms="+(now-lastHover));
  }
  void Dispatch(string reason){
   long now=clock.ElapsedMilliseconds;
   if(!enabled||done||now-lastClick<3000)return;
   lastClick=now;owner.wakeAttempts=0;
   Screen[] targets=owner.monitors;int index=owner.screens.SelectedIndex;
   DateTime when=DateTime.Now;
   var worker=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
    LogPower("shutdown-click",PowerOff,reason+" "+when.ToString("HH:mm:ss.fff"));
    SendPowerTo(targets,index,"shutdown-click",PowerOff);
   }));
   worker.Start();
  }
  readonly B251 owner;
  volatile bool enabled;
  public bool Enabled {
   get{return enabled;}
   set{enabled=value;if(!enabled){lastHover=-5000;ClearTarget();}}
  }
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
  [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Point p);
  delegate IntPtr MouseProc(int code,IntPtr message,IntPtr data);
  [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,MouseProc callback,IntPtr module,uint thread);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
  [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
  readonly MouseProc mouse;
  readonly Timer expiry=new Timer();
  readonly Stopwatch clock=Stopwatch.StartNew();
  IntPtr hook;
  volatile bool done;
  volatile string current;
  Rectangle bounds;
  int targetPid;
  long seen;

  static readonly string[] ja={"シャットダウン","再起動","スリープ","更新してシャットダウン","更新して再起動","休止状態","ロック"};
  static readonly string[] names={"Shut down","Restart","Sleep","Update and shut down","Update and restart","Hibernate","Lock"};
  static string Normalize(string name){
   return (name??"").Replace("&","").Replace(" ","").Replace("　","").Trim().ToLowerInvariant();
  }
  static string Classify(string name){
   string n=Normalize(name);
   n=System.Text.RegularExpressions.Regex.Replace(n,@"[（(][a-z][）)]$","");
   n=n.Replace("アップデートして","更新して").Replace("更新プログラムをインストールして","更新して");
   for(int i=0;i<ja.Length;i++){
    if(n==ja[i]||n==Normalize(names[i]))return names[i];
   }
   return null;
  }
  public static bool Test(){
   for(int i=0;i<ja.Length;i++)if(Classify(ja[i])!=names[i]||Classify(names[i])!=names[i])return false;
   return CheckClicks() && Classify("ロック(&L)")=="Lock" && Classify("Lock")=="Lock" && Classify("Lock screen settings")==null && Classify("シャットダウン(&U)")=="Shut down" && Classify("シャット ダウン")=="Shut down" && Classify("Update and shut down")!="Shut down"
    && Classify("Shutdown settings")==null && Classify("電源")==null && Classify(null)==null;
  }
  static int PidAt(Point p){
   int pid;GetWindowThreadProcessId(WindowFromPoint(p),out pid);return pid;
  }
  static bool StartHost(int pid){
   if(pid<=0)return false;
   using(Process proc=Process.GetProcessById(pid))
    return String.Equals(proc.ProcessName,"StartMenuExperienceHost",StringComparison.OrdinalIgnoreCase);
  }
  // Run cross-process UI Automation on an MTA worker. Inspect only Start menu elements.
  static string MatchElement(System.Windows.Automation.AutomationElement el,Point p,int pid,out Rectangle box,bool menu=false){
   box=Rectangle.Empty;
   var c=el.Current;
   if(c.ProcessId!=pid)return null;
   var r=c.BoundingRectangle;
   if(r.IsEmpty||(!menu&&!r.Contains(p.X,p.Y))||r.Height>180||!c.IsEnabled||c.IsOffscreen)return null;
   string name=c.Name??"";
   string action=Classify(name);
   if(action==null && String.IsNullOrWhiteSpace(name))action=Classify(c.AutomationId);
   if(action==null)return null;
   box=Rectangle.FromLTRB((int)r.Left,(int)r.Top,(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
   return action;
  }
  string Lookup(Point p,int pid,out Rectangle box){
   box=Rectangle.Empty;
   var root=System.Windows.Automation.AutomationElement.FromHandle(WindowFromPoint(p));
   if(root!=null&&root.Current.ProcessId==pid){
    var list=root.FindAll(System.Windows.Automation.TreeScope.Descendants,
     new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.MenuItem));
    foreach(System.Windows.Automation.AutomationElement child in list){
     if(MatchElement(child,p,pid,out box,true)=="Shut down")return "Shut down";
    }
    if(list.Count>0)return null;
   }
   var el=System.Windows.Automation.AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
   for(int depth=0;depth<7 && el!=null;depth++){
    if(el.Current.ProcessId!=pid)break;
    string action=MatchElement(el,p,pid,out box);
    if(action!=null)return action;
    el=System.Windows.Automation.TreeWalker.RawViewWalker.GetParent(el);
   }
   return null;
  }
  void Watch(){
   int lastPid=0;bool isStart=false;long checkedAt=-1000;
   while(!done){
    if(!enabled){System.Threading.Thread.Sleep(200);continue;}
    string action=null;Rectangle box=Rectangle.Empty;int pid=0;
    try{
     Point p;
     if(GetPhysicalCursorPos(out p)){
      pid=PidAt(p);
      if(pid!=lastPid||clock.ElapsedMilliseconds-checkedAt>500){
       isStart=StartHost(pid);lastPid=pid;checkedAt=clock.ElapsedMilliseconds;
      }

      if(isStart)action=Lookup(p,pid,out box);
     }
    }catch(Exception){isStart=false;lastPid=0;}
    if(done)return;
    try{if(isStart||current!=null)owner.Invoke((Action)delegate{Observe(action,box,pid);});}
    catch(InvalidOperationException){return;}
    System.Threading.Thread.Sleep(isStart?40:75);
   }
  }
  void ClearTarget(){
   current=null;inside=false;sample.Stop();
   if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
  }
  void Observe(string action,Rectangle box,int pid){
   if(done)return;
   Point p;
   if(action!=null&&action!="Shut down")lastHover=-5000;
   if(!enabled||action!="Shut down"||!GetPhysicalCursorPos(out p)||PidAt(p)!=pid||PidAt(new Point(box.Left+box.Width/2,box.Top+box.Height/2))!=pid){ClearTarget();return;}
   bounds=box;targetPid=pid;seen=clock.ElapsedMilliseconds;
   if(action==current)return;
   current=action;sample.Start();Sample();
   if(hook==IntPtr.Zero)hook=SetWindowsHookEx(14,mouse,GetModuleHandle(null),0);
   if(hook==IntPtr.Zero){LogPower("watcher",PowerOff,"hook unavailable "+Marshal.GetLastWin32Error());}
   else LogPower("watcher",PowerOff,"Shut down armed");
  }
  long lastClick=-3000;
  static bool Trigger(int message,bool match,long sinceLast){
   return message==0x201&&match&&sinceLast>=2000;
  }
  static bool CheckClicks(){
   return Fallback(true,586,4000)&&!Fallback(true,901,4000)&&!Fallback(false,200,4000)&&!Fallback(true,100,600)&&Trigger(0x201,true,2500)&&!Trigger(0x202,true,2500)
    && !Trigger(0x201,false,2500)&&!Trigger(0x201,true,100);
  }
  IntPtr MouseEvent(int code,IntPtr msg,IntPtr data){
   try{
    int m=msg.ToInt32();
    if(code>=0 && m==0x201){
     Point p=new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));
     long now=clock.ElapsedMilliseconds;
     bool match=!done&&enabled&&current=="Shut down"&&now-seen<250&&bounds.Contains(p)&&PidAt(p)==targetPid;
     if(Trigger(m,match,now-lastClick))Dispatch("mouse-down");
     else if(!match)lastHover=-5000;
    }
   }catch(Exception){}
   return CallNextHookEx(IntPtr.Zero,code,msg,data);
  }
  public ShutdownWatcher(B251 app){
   owner=app;mouse=MouseEvent;sample.Interval=15;sample.Tick+=delegate{Sample();};
   expiry.Interval=150;expiry.Tick+=delegate{if(current!=null&&clock.ElapsedMilliseconds-seen>300)ClearTarget();};
   expiry.Start();
   var worker=new System.Threading.Thread(Watch);worker.SetApartmentState(System.Threading.ApartmentState.MTA);worker.IsBackground=true;worker.Start();
  }
  public void Dispose(){done=true;expiry.Dispose();ClearTarget();sample.Dispose();}
 }

 [STAThread] static int Main(string[] args){
  if(args.Length>1)return 2;
  if(args.Length==1 && args[0]=="--test"){
   byte[] a=new byte[100],b=new byte[100];b[0]=50;b[4]=255;
   return !ShutdownWatcher.Test()||!TestCommands()||!UniquePair(1,1)||UniquePair(0,1)||UniquePair(2,1)||UniquePair(1,0)||UniquePair(1,2)||!TestPointer()||!Changed(a,b,2)||Changed(a,b,3)||Changed(a,a,1)||Decide(799,800,false)!=3||Decide(800,800,false)!=2||Decide(0,800,true)!=131||BitConverter.ToString(Packet(3))!="A0-B0-A2-02-03-A3"||BitConverter.ToString(Packet(2))!="A0-B0-A2-02-02-A2"||BitConverter.ToString(Packet(131))!="A0-B0-A2-02-83-23"?1:0;
  }
  SetProcessDPIAware();
  if(args.Length==1 && args[0]!="--manual" && args[0]!="--tray-test" && args[0]!="--probe"){
   try{
    return RunCommand(args[0],delegate(string source,uint value){
     using(B251 f=new B251()){return f.SendPower(source,value);}
    },SavePowerSetting);
   }catch{return 1;}
  }
  Application.EnableVisualStyles();if(args.Length>0 && args[0]=="--tray-test")return TestTray();if(args.Length>0 && args[0]=="--probe"){using(B251 f=new B251()){f.language.SelectedIndex=1;
   if(f.start.Text!="Start auto switching"||!f.state.Text.StartsWith("Ready"))return 5;
   f.tick.Start();f.Status("判定のみ","Test only");f.language.SelectedIndex=0;
   if(f.start.Text!="停止"||f.state.Text!="判定のみ")return 6;
   f.language.SelectedIndex=1;if(f.start.Text!="Stop"||f.state.Text!="Test only")return 7;
   f.Stop();if(!f.state.Text.StartsWith("Stopped"))return 8;
   f.ScanDevices();f.ScanDevices();f.Recheck();
   if(f.tick.Enabled || f.port!=null)return 28;
   f.wantLive=true;f.ports.Items.Clear();f.StartOnLaunch(false);
   if(f.tick.Enabled)return 29;
   f.Recheck(false);
   if(!f.tick.Enabled||f.port!=null||f.mode!=3||f.start.Text!="Stop")return 20;
   f.layoutDirty=true;f.Recheck(false);
   if(!f.tick.Enabled||f.layoutDirty||f.port!=null)return 40;
   f.wantLive=false;f.Stop();f.layoutDirty=true;f.Recheck(false);
   if(f.tick.Enabled||f.port!=null)return 41;
   if(!f.WithDisplay(delegate(IntPtr h){return h!=IntPtr.Zero;}))return 9;
   byte[] blank=new byte[f.cur.Length];foreach(Screen s in f.monitors){f.area=s.Bounds;f.SampleScreen();if(!Changed(f.cur,blank,20))return 30+Array.IndexOf(f.monitors,s);}return f.ports.Items.Count!=1?3:f.screens.SelectedIndex<0?4:0;}}B251 app=new B251();app.EnableExitPower();
  app.wantLive=args.Length==0;
  app.Shown+=delegate{app.StartWatcher();app.wakeAttempts=app.wantLive?16:0;app.StartupWake();app.reconnect.Interval=2000;app.reconnect.Tick+=delegate{app.StartupWake();app.Recheck();};app.reconnect.Start();app.Recheck();};
  Application.Run(app);return 0;
 }
 void Place(Control c,string s,int x,int y,int w,int h){
  c.Text=s;c.SetBounds(x,y,w,h);Controls.Add(c);
 }

 readonly ComboBox language=new ComboBox();
 readonly Label displayLabel=new Label(),portLabel=new Label(),idleLabel=new Label(),pointsLabel=new Label(),hint=new Label();
 static readonly string pref=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"B251AutoRefresh","language.txt");
 string statusJa="待機中   /   純正ツールを終了してから開始してください";
 string statusEn="Ready   /   Close the Bigme utility before starting.";
 string L(string ja,string en){return language.SelectedIndex==1?en:ja;}
 void Status(string ja,string en){statusJa=ja;statusEn=en;state.Text=L(ja,en);}
 void Report(Exception ex){
  Stop();
  if(ex is ExternalException)Status("画面取得に失敗しました","Could not capture the display.");
  else if(ex is UnauthorizedAccessException)Status("ポートにアクセスできません。純正ツールを閉じてください。","Port access denied. Close the Bigme utility and try again.");
  else if(ex is TimeoutException)Status("USB 通信がタイムアウトしました。","USB communication timed out.");
  else Status("USB 接続と画面設定を確認してください。 "+ex.GetType().Name,"Check the USB connection and display settings. "+ex.GetType().Name);
 }

 readonly NotifyIcon tray=new NotifyIcon();
 readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
 readonly ToolStripMenuItem openItem=new ToolStripMenuItem(),exitItem=new ToolStripMenuItem();
 bool quitting;
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 static Icon MonitorIcon(){
  using(Bitmap image=new Bitmap(32,32))
  using(Graphics g=Graphics.FromImage(image)){
   g.FillRectangle(Brushes.White,1,3,30,22);
   g.FillRectangle(Brushes.MidnightBlue,3,5,26,18);
   g.FillRectangle(Brushes.Turquoise,6,8,20,12);
   g.FillRectangle(Brushes.White,13,25,6,3);
   g.FillRectangle(Brushes.White,8,28,16,2);
   IntPtr h=image.GetHicon();
   try{using(Icon temp=Icon.FromHandle(h))return (Icon)temp.Clone();}
   finally{DestroyIcon(h);}
  }
 }
 void TrayStatus(){
  string label=state.Text.Replace("\r"," ").Replace("\n"," ");
  tray.Text="B251 | "+label.Substring(0,Math.Min(label.Length,55));
 }
 void ToTray(){
  if(quitting||IsDisposed)return;
  TrayStatus();tray.Visible=true;Hide();
 }
 void RestoreWindow(){
  Show();WindowState=FormWindowState.Normal;Activate();tray.Visible=false;
 }
 static bool ShouldHide(CloseReason reason,bool exiting){
  return !exiting && reason==CloseReason.UserClosing;
 }
 void SetupTray(){
  Icon=MonitorIcon();tray.Icon=Icon;
  trayMenu.Items.Add(openItem);trayMenu.Items.Add(new ToolStripSeparator());trayMenu.Items.Add(exitItem);
  tray.ContextMenuStrip=trayMenu;
  openItem.Click+=delegate{RestoreWindow();};
  exitItem.Click+=delegate{QuitFromTray();};
  tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)RestoreWindow();};
  state.TextChanged+=delegate{if(tray.Visible)TrayStatus();};
  Resize+=delegate{if(WindowState==FormWindowState.Minimized && Visible)ToTray();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(ShouldHide(e.CloseReason,quitting)){e.Cancel=true;ToTray();}
  };
  Disposed+=delegate{
   SystemEvents.DisplaySettingsChanged-=DisplayChange;
   if(watcher!=null)watcher.Dispose();
   reconnect.Dispose();syncPower.Dispose();tick.Stop();tick.Dispose();if(port!=null){try{port.Dispose();}catch{}port=null;}
   tray.Visible=false;tray.Dispose();trayMenu.Dispose();bmp.Dispose();Icon.Dispose();
  };
 }
 static int TestTray(){
  if(ShouldHide(CloseReason.WindowsShutDown,false)||ShouldHide(CloseReason.ApplicationExitCall,false)
   ||ShouldHide(CloseReason.UserClosing,true)||!ShouldHide(CloseReason.UserClosing,false))return 10;
  using(B251 f=new B251()){
   f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Opacity=0;
   int sends=0;
   f.configured=true;f.sendPower=delegate{sends++;return true;};
   f.Show();f.language.SelectedIndex=1;
   string presses="";
   f.sendPower=delegate(string src,uint v){if(src=="manual")presses+=v.ToString();else if(v==4)sends++;else sends=-100;return true;};
   foreach(bool enabled in new bool[]{false,true}){
    f.powerOff.Checked=f.configured=enabled;
    f.powerOnNow.PerformClick();
    if(f.powerHint.Text!="Power-on command sent."||f.powerOff.Checked!=enabled)return 26;
    f.powerNow.PerformClick();
    if(f.powerHint.Text!="Power-off command sent.")return 27;
    if(!f.Visible||f.powerOff.Checked!=enabled||f.manualResult!=true)return 24;
   }
   if(presses!="1414"||sends!=0||f.powerOnNow.Top<f.powerOff.Bottom||f.powerNow.Top<f.powerOnNow.Bottom||f.powerHint.Top<f.powerNow.Bottom)return 25;
   if(f.openItem.Text!="Open"||f.exitItem.Text!="Exit")return 11;
   f.tick.Interval=60000;f.tick.Start();
   f.WindowState=FormWindowState.Minimized;Application.DoEvents();
   if(f.Visible||!f.tray.Visible||!f.tick.Enabled)return 12;
   f.openItem.PerformClick();
   Application.DoEvents();if(!f.Visible)return 13;if(f.WindowState!=FormWindowState.Normal)return 17;if(f.tray.Visible)return 18;
   f.language.SelectedIndex=0;
   if(f.openItem.Text!="開く"||f.exitItem.Text!="終了")return 14;
   f.Close();
   if(f.Visible||!f.tray.Visible||!f.tick.Enabled||f.IsDisposed)return 15;
   if(sends!=0)return 19;
   f.exitItem.PerformClick();
   if(!f.IsDisposed||sends!=1)return 16;
   f.QuitFromTray();
   if(sends!=1)return 22;
  }
  using(B251 f=new B251()){
   int sends=0;f.sendPower=delegate{sends++;return true;};
   f.exitItem.PerformClick();
   return sends==0?0:23;
  }
 }
 void Translate(){
  openItem.Text=L("開く","Open");exitItem.Text=L("終了","Exit");
  shutdownOff.Text=L("スタートの「シャットダウン」クリック時に DPM オフ","DPM off when clicking Shut down in Start");
  powerOff.Text=L("トレイの「終了」で B251 をオフにする (DDC/CI)","Turn off B251 on tray menu Exit (DDC/CI)");
  powerOnNow.Text=L("B251 の電源を今すぐオンにする","Turn on B251 now");
  powerNow.Text=L("B251 の電源を今すぐオフにする","Turn off B251 now");
  UpdatePowerHint();
  displayLabel.Text=L("対象画面","Display");
  portLabel.Text=L("USB 制御ポート","USB port");
  idleLabel.Text=L("静止時間 (ms)","Idle time (ms)");
  pointsLabel.Text=L("変化点数","Changed pixels");
  anti.Text=L("Video で Anti-Shake を使う（対応機のみ）","Enable Anti-Shake in Video mode (if supported)");
  hint.Text=L("画面やポインターが動くと Video、静止後は Image。","Video on screen or pointer movement. Image when idle.");
  test.Text=L("判定テスト","Test detection");
  start.Text=tick.Enabled?L("停止","Stop"):L("自動切替を開始","Start auto switching");
  state.Text=L(statusJa,statusEn);
 }
 void SetupLanguage(){
  Place(new Label(),"言語 / Language",20,22,135,26);
  Place(language,"",165,18,290,30);
  language.DropDownStyle=ComboBoxStyle.DropDownList;
  language.Items.AddRange(new object[]{"日本語","English"});
  bool en=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ja";
  try{if(System.IO.File.Exists(pref))en=System.IO.File.ReadAllText(pref).Trim()=="en";}catch{}
  language.SelectedIndex=en?1:0;
  language.SelectedIndexChanged+=delegate{Translate();};
  language.SelectionChangeCommitted+=delegate{
   try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(pref));System.IO.File.WriteAllText(pref,L("ja","en"));}
   catch{MessageBox.Show(L("言語設定を保存できませんでした。","Could not save your language preference."));}
  };
  Translate();
 }
 B251(){
  Text="B251   /   Auto Refresh  1.9.3"; Font=new Font("Yu Gothic UI",10);
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(500,462);
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Place(displayLabel,"",20,22,110,26);Place(screens,"",145,18,310,30);
  screens.DropDownStyle=ports.DropDownStyle=ComboBoxStyle.DropDownList;
  Place(portLabel,"",20,62,120,26);Place(ports,"",145,58,310,30);
  ScanDevices();
  Place(idleLabel,"",20,102,120,26);Place(delay,"",145,98,85,28);
  delay.Maximum=5000;delay.Minimum=300;delay.Increment=100;delay.Value=800;
  Place(pointsLabel,"",240,102,125,26);Place(threshold,"",365,98,90,28);
  threshold.Maximum=3000;threshold.Minimum=1;threshold.Value=18;
  Place(anti,"Video で Anti-Shake を使う（対応機のみ）",20,137,440,30);
  Place(hint,"",20,178,450,26);
  Place(test,"判定テスト",20,220,132,44);Place(start,"自動切替を開始",165,220,290,44);
  Place(state,"待機中   /   純正ツールを終了してから開始してください",20,280,450,60);
  foreach(Control control in Controls)control.Top+=48;
  Place(powerOff,"",20,state.Bottom+8,460,32);
  Place(powerOnNow,"",20,powerOff.Bottom+4,460,38);
  Place(powerNow,"",20,powerOnNow.Bottom+4,460,38);
  Place(powerHint,"",20,powerNow.Bottom+6,460,44);
  screens.SelectedIndexChanged+=delegate{manualResult=null;UpdatePowerHint();};
  powerOnNow.Click+=delegate{ManualPower(PowerOn);};
  powerNow.Click+=delegate{ManualPower(PowerOff);};
  Place(shutdownOff,"",20,powerHint.Bottom+2,460,36);
  ClientSize=new Size(ClientSize.Width,shutdownOff.Bottom+12);
  SetupLanguage();
  test.Click+=delegate{wakeAttempts=0;wantLive=false;Begin(false);};
  start.Click+=delegate{
   if(tick.Enabled){wakeAttempts=0;wantLive=false;Stop();}
   else{wantLive=screens.SelectedIndex>=0&&IsTarget(monitors[screens.SelectedIndex]);Begin(true);}
  };
  tick.Interval=15;tick.Tick+=delegate{try{Frame();}catch(Exception e){Report(e);}};
  SetupTray();
  SystemEvents.DisplaySettingsChanged+=DisplayChange;

 }
 readonly Timer reconnect=new Timer();
 bool wantLive,layoutDirty;
 static void ReplaceItems(ComboBox box,System.Collections.Generic.List<string> items,int preferred){
  bool same=box.Items.Count==items.Count;
  for(int i=0;same&&i<items.Count;i++)same=box.Items[i].ToString()==items[i];
  if(same)return;
  string old=box.SelectedItem as string;
  box.BeginUpdate();
  try{
   box.Items.Clear();box.Items.AddRange(items.ToArray());
   box.SelectedIndex=preferred>=0?preferred:items.IndexOf(old);
  }finally{box.EndUpdate();}
 }
 void ScanDevices(){
  monitors=Screen.AllScreens;
  var names=new System.Collections.Generic.List<string>();
  var labels=new System.Collections.Generic.List<string>();
  foreach(Screen s in monitors){
   Rectangle r=s.Bounds;labels.Add((IsTarget(s)?"DS-DP  ":"")+s.DeviceName+"    "+r.Width+" × "+r.Height+"    X="+r.X);
  }

  using(RegistryKey k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_0483&PID_5750&MI_01")){
   if(k!=null)foreach(string id in k.GetSubKeyNames()){
    using(RegistryKey p=k.OpenSubKey(id+@"\Device Parameters")){
     if(p==null)continue;string name=p.GetValue("PortName") as string;
     if(name!=null && Array.IndexOf(SerialPort.GetPortNames(),name)>=0&&!names.Contains(name))names.Add(name);
    }
   }
  }
  int target=Array.FindAll(monitors,IsTarget).Length==1?Array.FindIndex(monitors,IsTarget):-1;
  ReplaceItems(screens,labels,target);
  ReplaceItems(ports,names,names.Count==1?0:-1);
 }
 void Recheck(bool live=true){
  if(quitting||IsDisposed||screens.DroppedDown||ports.DroppedDown)return;
  try{
   if(tick.Enabled && !layoutDirty){
    if(port==null)return;
    if(port.IsOpen && Array.IndexOf(SerialPort.GetPortNames(),port.PortName)>=0
       && (!wantLive || IsTarget(monitors[screens.SelectedIndex])))return;
   }
   if(tick.Enabled)Stop();
   layoutDirty=false;ScanDevices();
   if(wantLive)StartOnLaunch(live);
  }catch(Exception ex){Report(ex);}
 }
 void DisplayChange(object s,EventArgs e){
  if(!IsHandleCreated||IsDisposed)return;
  try{BeginInvoke((Action)delegate{
   if(IsDisposed||quitting)return;
   layoutDirty=true;
   if(tick.Enabled)Stop();
   reconnect.Stop();reconnect.Start();
  });}catch(InvalidOperationException){}
 }
 void SampleScreen(){
  IntPtr src=GetDC(IntPtr.Zero);
  if(src==IntPtr.Zero)throw new ExternalException();
  try{using(Graphics g=Graphics.FromImage(bmp)){
   IntPtr dst=g.GetHdc();
   try{SetStretchBltMode(dst,3);
    if(!StretchBlt(dst,0,0,W,H,src,area.X,area.Y,area.Width,area.Height,0x00CC0020))throw new ExternalException();
   }finally{g.ReleaseHdc(dst);}
  }}finally{ReleaseDC(IntPtr.Zero,src);}
  BitmapData data=bmp.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
  try{Marshal.Copy(data.Scan0,cur,0,cur.Length);}finally{bmp.UnlockBits(data);}
 }
 void Begin(bool live){
  if(screens.SelectedIndex<0){Status("対象画面を選んでください","Select a display.");return;}
  if(live&&ports.SelectedIndex<0){Status("B251 の USB 接続を確認してください","Check the B251 USB connection.");return;}
  try{
   area=monitors[screens.SelectedIndex].Bounds;
   if(live){port=new SerialPort(ports.Text,115200);port.WriteTimeout=400;port.Open();}
   screens.Enabled=ports.Enabled=test.Enabled=false;start.Text=L("停止","Stop");
   previousPointer=Cursor.Position;nextSample=0;mode=0;motion=0;last=-500;time.Restart();tick.Start();Frame();
  }catch(Exception e){Report(e);}
 }
 void Frame(){
  long now=time.ElapsedMilliseconds;
  Point pointer=Cursor.Position;
  bool moved=PointerMoved(area,previousPointer,pointer);
  previousPointer=pointer;
  if(moved)motion=now;
  if(mode==0||(!moved && now>=nextSample)){
   SampleScreen();now=time.ElapsedMilliseconds;nextSample=now+50;
   if(mode==0||Changed(cur,prev,(int)threshold.Value))motion=now;
   byte[] tmp=prev;prev=cur;cur=tmp;
  }
  int next=Decide(now-motion,(int)delay.Value,anti.Checked);
  if(port!=null&&port.BytesToRead>0)port.DiscardInBuffer();
  if(next==mode||(mode!=2 && now-last<150))return;
  if(port!=null){byte[] data=Packet(next);port.Write(data,0,data.Length);}
  mode=next;last=now;
  string current=(mode==2?"Image":mode==3?"Video":"Video + Anti-Shake");
  Status((port==null?"判定のみ   /   ":"送信済み   /   ")+current,(port==null?"Test only   /   ":"Sent   /   ")+current);
  if(Visible&&Bounds.IntersectsWith(area)&&WindowState!=FormWindowState.Minimized){
   state.Update();SampleScreen();Buffer.BlockCopy(cur,0,prev,0,cur.Length);
  }
 }
 void Stop(){
  tick.Stop();if(port!=null){try{port.Dispose();}catch{}port=null;}
  screens.Enabled=ports.Enabled=test.Enabled=true;start.Text=L("自動切替を開始","Start auto switching");Status("停止中   /   最後のモードを維持","Stopped   /   Last mode retained.");
 }
}
