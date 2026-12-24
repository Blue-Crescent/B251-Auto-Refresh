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
 static int Decide(long idle,int wait,bool antiShake){return idle>=wait?2:(antiShake?131:3);}
 [STAThread] static int Main(string[] args){
  if(args.Length>0 && args[0]=="--test"){
   byte[] a=new byte[100],b=new byte[100];b[0]=50;b[4]=255;
   return !TestPointer()||!Changed(a,b,2)||Changed(a,b,3)||Changed(a,a,1)||Decide(799,800,false)!=3||Decide(800,800,false)!=2||Decide(0,800,true)!=131||BitConverter.ToString(Packet(3))!="A0-B0-A2-02-03-A3"||BitConverter.ToString(Packet(2))!="A0-B0-A2-02-02-A2"||BitConverter.ToString(Packet(131))!="A0-B0-A2-02-83-23"?1:0;
  }
  SetProcessDPIAware();Application.EnableVisualStyles();if(args.Length>0 && args[0]=="--probe"){using(B251 f=new B251()){f.language.SelectedIndex=1;
   if(f.start.Text!="Start auto switching"||!f.state.Text.StartsWith("Ready"))return 5;
   f.tick.Start();f.Status("判定のみ","Test only");f.language.SelectedIndex=0;
   if(f.start.Text!="停止"||f.state.Text!="判定のみ")return 6;
   f.language.SelectedIndex=1;if(f.start.Text!="Stop"||f.state.Text!="Test only")return 7;
   f.Stop();if(!f.state.Text.StartsWith("Stopped"))return 8;
   foreach(Screen s in f.monitors){f.area=s.Bounds;f.SampleScreen();if(!Changed(f.cur,f.prev,20))return 2;}return f.ports.Items.Count!=1?3:f.screens.SelectedIndex<0?4:0;}}Application.Run(new B251());return 0;
 }
 void Place(Control c,string s,int x,int y,int w,int h){
  c.Text=s;c.SetBounds(x,y,w,h);Controls.Add(c);
 }

 readonly ComboBox language=new ComboBox();
 readonly Label displayLabel=new Label(),portLabel=new Label(),idleLabel=new Label(),pointsLabel=new Label(),hint=new Label();
 readonly string pref=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"B251AutoRefresh","language.txt");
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
 void Translate(){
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
  Text="B251   /   Auto Refresh  1.2"; Font=new Font("Yu Gothic UI",10);
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(480,395);
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Place(displayLabel,"",20,22,110,26);Place(screens,"",145,18,310,30);
  screens.DropDownStyle=ports.DropDownStyle=ComboBoxStyle.DropDownList;
  foreach(Screen s in monitors){
   Rectangle r=s.Bounds;screens.Items.Add((IsTarget(s)?"DS-DP  ":"")+s.DeviceName+"    "+r.Width+" × "+r.Height+"    X="+r.X);
  }
  if(Array.FindAll(monitors,IsTarget).Length==1)screens.SelectedIndex=Array.FindIndex(monitors,IsTarget);if(monitors.Length==1)screens.SelectedIndex=0;
  Place(portLabel,"",20,62,120,26);Place(ports,"",145,58,310,30);
  using(RegistryKey k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_0483&PID_5750&MI_01")){
   if(k!=null)foreach(string id in k.GetSubKeyNames()){
    using(RegistryKey p=k.OpenSubKey(id+@"\Device Parameters")){
     if(p==null)continue;string name=p.GetValue("PortName") as string;
     if(name!=null && Array.IndexOf(SerialPort.GetPortNames(),name)>=0&&!ports.Items.Contains(name))ports.Items.Add(name);
    }
   }
  }
  if(ports.Items.Count==1)ports.SelectedIndex=0;
  Place(idleLabel,"",20,102,120,26);Place(delay,"",145,98,85,28);
  delay.Maximum=5000;delay.Minimum=300;delay.Increment=100;delay.Value=800;
  Place(pointsLabel,"",240,102,125,26);Place(threshold,"",365,98,90,28);
  threshold.Maximum=3000;threshold.Minimum=1;threshold.Value=18;
  Place(anti,"Video で Anti-Shake を使う（対応機のみ）",20,137,440,30);
  Place(hint,"",20,178,450,26);
  Place(test,"判定テスト",20,220,132,44);Place(start,"自動切替を開始",165,220,290,44);
  Place(state,"待機中   /   純正ツールを終了してから開始してください",20,280,450,60);
  foreach(Control control in Controls)control.Top+=48;
  SetupLanguage();
  test.Click+=delegate{Begin(false);};start.Click+=delegate{if(tick.Enabled)Stop();else Begin(true);};
  tick.Interval=15;tick.Tick+=delegate{try{Frame();}catch(Exception e){Report(e);}};
  FormClosing+=delegate{Stop();bmp.Dispose();};
  SystemEvents.DisplaySettingsChanged+=DisplayChange;
  FormClosed+=delegate{SystemEvents.DisplaySettingsChanged-=DisplayChange;};
 }
 void DisplayChange(object s,EventArgs e){if(IsHandleCreated)BeginInvoke((Action)delegate{Stop();Status("画面構成が変わりました。アプリを再起動してください。","Display configuration changed. Restart the app.");start.Enabled=test.Enabled=false;});}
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
  if(live&&ports.SelectedIndex<0){Status("B251 の USB 接続を確認してアプリを再起動してください","Check the B251 USB connection and restart the app.");return;}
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
  if(Bounds.IntersectsWith(area)&&WindowState!=FormWindowState.Minimized){
   state.Update();SampleScreen();Buffer.BlockCopy(cur,0,prev,0,cur.Length);
  }
 }
 void Stop(){
  tick.Stop();if(port!=null){try{port.Dispose();}catch{}port=null;}
  screens.Enabled=ports.Enabled=test.Enabled=true;start.Text=L("自動切替を開始","Start auto switching");Status("停止中   /   最後のモードを維持","Stopped   /   Last mode retained.");
 }
}
