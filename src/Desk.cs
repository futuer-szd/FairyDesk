using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Timer=System.Windows.Forms.Timer;

static class Local {
 internal const string Prompt="主人，任务已结束，请查看结果。";
 internal const string Compact="主人，上下文压缩已完成。";
 internal const string Approval="主人，有一项操作需要您确认。";
 internal static string Sid=WindowsIdentity.GetCurrent().User.Value;
 internal static string Channel=@"Local\FairyDesk_v1_"+Sid;
 internal static string Folder=AppDomain.CurrentDomain.BaseDirectory;
 static string FileName=Path.Combine(Folder,"preferences.txt");
 internal static int Mode=1;
 internal static bool Notify;
 internal static void Read(){
  Mode=1;Notify=false;
  if(!File.Exists(FileName))return;
  foreach(string s in File.ReadLines(FileName)){
   if(s=="mode=0")Mode=0;
   if(s=="mode=2")Mode=2;
   if(s=="mode=3")Mode=3;
   if(s=="permission=1")Notify=true;
  }
 }
 internal static void Save(int mode,bool notify){
  if(File.Exists(FileName))Read();
  File.WriteAllText(FileName,"mode="+mode+"\r\npermission="+(notify?1:0)+"\r\n",new UTF8Encoding(false));
  Mode=mode;Notify=notify;
 }
 internal static string Clean(string input,int limit){
  if(String.IsNullOrWhiteSpace(input))return "";
  string raw=input.Substring(0,Math.Min(60000,input.Length)).Replace("\r","");
  var output=new StringBuilder();bool fence=false;
  foreach(string line in raw.Split('\n')){
   string s=line.Trim();
   if(s.StartsWith("~~~")||s.StartsWith(new string((char)96,3))){fence=!fence;continue;}
   if(fence||s==""||line.StartsWith("    ")||line.StartsWith("\t")||s.StartsWith("|")||s.Count(c=>c=='|')>=2||s.StartsWith("::"))continue;
   if(Regex.IsMatch(s,@"(?i)(password|passwd|access[-_ ]?token|private key|bearer\s+|api[-_ ]?key|secret|口令|密钥|密码|验证码|sk-[\w-]{12,}|[a-z0-9_-]{36,})"))continue;
   s=Regex.Replace(s,@"!\[[^\]]*\]\([^)]+\)","");
   s=Regex.Replace(s,@"\[([^\]]+)\]\([^)]+\)","$1");
   s=Regex.Replace(s,@"(?i)(?:https?://|www\.)[^\s，。；！]+|[a-z]:[\\/][^\s，。]+|[\w.+-]+@[\w.-]+"," ");
   s=Regex.Replace(s,"\x60[^\x60]*\x60"," ");
   s=Regex.Replace(s,@"^\s*(?:#+|[-*+>]|[0-9]+[.)、])\s*","").Replace("**","").Replace("__","").Trim();
   s=Regex.Replace(s,@"\[(?:停顿[^\]]*|[a-zA-Z:ü]+[0-9])\]","");
   s=Regex.Replace(s,@"\s+"," ").Trim();
   if(!Regex.IsMatch(s,@"[\u3400-\u9fffA-Za-z0-9]"))continue;
   if(output.Length>0)output.Append('\n');
   output.Append(s);
   if(output.Length>limit)break;
  }
  string result=output.ToString();
  if(result.Length<=limit)return result;
  int cut=result.LastIndexOfAny("。？！!?\n".ToCharArray(),limit-1);
  if(cut>=limit/3)return result.Substring(0,cut+1).Trim();
  int shortCut=result.LastIndexOfAny("，,；; ".ToCharArray(),limit-1);
  return result.Substring(0,shortCut>=limit/2?shortCut:limit).Trim()+"。";
 }
 internal static string Summary(string clean){
  if(clean.Length<=160)return clean;
  var sentences=Regex.Split(clean,@"(?<=[。！？!?])|\n+").Select(s=>s.Trim()).Where(s=>s.Length>0).ToList();
  // Prefer a result plus an actionable follow-up. Keep their original order.
  var scores=sentences.Select((s,i)=>new {text=s,index=i,rank=
   (i==0?4:0)+(Regex.IsMatch(s,"已完成|已修复|已生成|结果|成功|验证|通过|完成了")?5:0)
   +(Regex.IsMatch(s,"仍需|未通过|失败|需要你|需要您|未能|建议|下一步|待确认|无法|注意")?7:0)
   -(s.Length<7?4:0)});
  var picked=new SortedDictionary<int,string>();int room=160;
  foreach(var item in scores.OrderByDescending(x=>x.rank)){
   if(item.text.Length+1>room)continue;
   picked.Add(item.index,item.text);room-=item.text.Length+1;
   if(picked.Count==3)break;
  }
  return picked.Count>0?String.Join("\n",picked.Values):Clean(clean,159);
 }
 internal static string HookLine(string raw,int mode,bool notify){
  var obj=new JavaScriptSerializer{MaxJsonLength=2097152}.Deserialize<Dictionary<string,object>>(raw);
  object val;
  if(obj==null||!obj.TryGetValue("hook_event_name",out val))return "";
  string name=val as string;
  if(name=="PermissionRequest")return notify?Approval:"";
  if(name=="PostCompact")return Compact;
  if(name!="Stop"||mode==0)return "";
  if(obj.ContainsKey("agent_id")&&obj["agent_id"]!=null)return "";
  if(mode==1)return Prompt;
  string text=obj.TryGetValue("last_assistant_message",out val)?val as string:null;
  string clean=Clean(text,mode==2?5000:1199);
  if(mode==2)clean=Summary(clean);
  return clean.Length>0?clean:Prompt;
 }
 internal static dynamic NewSpeaker(){
  dynamic s=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice",true));
  dynamic token=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectToken",true));
  token.SetId(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Speech\Voices\Tokens\FairyLocal_ZhCN_v1","",false);
  s.Voice=token;
  return s;
 }
 internal static void KillPlayback(dynamic s,bool paused){
  if(s==null)return;
  try{if(paused)s.Resume();s.Speak("",3);s.WaitUntilDone(2000);}catch{}
 }
 internal static dynamic ComFile(){return Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream",true));}
 internal static int Hook(bool check,int overrideMode=0){
  try{
   Read();
   using(var input=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8)){
    string line=HookLine(input.ReadToEnd(),check&&overrideMode>0?overrideMode:Mode,check&&overrideMode>0?true:Notify);
    if(String.IsNullOrWhiteSpace(line))return check&&overrideMode>0?4:0;
    using(var lockObj=new Mutex(false,Channel+"_hook"))
    using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,Channel+"_stop"))
    using(var pause=new EventWaitHandle(false,EventResetMode.AutoReset,Channel+"_pause")){
     bool acquired=false;
     try{
      try{acquired=lockObj.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
      if(!acquired)return check?3:0;
      dynamic s=NewSpeaker(),stream=null;bool paused=false;
      try{
       if(check)s.AudioOutputStream=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream",true));
       string audio=Path.Combine(Folder,"data",line==Prompt?"ready.wav":line==Compact?"compact.wav":"approval.wav");
       if((line==Prompt||line==Approval||line==Compact)&&File.Exists(audio)){
        stream=ComFile();stream.Open(audio,0,false);s.SpeakStream(stream,1);
       }else s.Speak(line,17);
       var clock=Stopwatch.StartNew();
       while(!s.WaitUntilDone(40)){
        if(stop.WaitOne(0)||clock.Elapsed.TotalSeconds>415){KillPlayback(s,paused);break;}
        if(pause.WaitOne(0)){if(paused)s.Resume();else s.Pause();paused=!paused;}
       }
       if(check&&(((byte[])s.AudioOutputStream.GetData()).Length<12000||s.Status.LastHResult<0))return 2;
      }finally{if(stream!=null){stream.Close();Marshal.FinalReleaseComObject(stream);}Marshal.FinalReleaseComObject(s);}
     }finally{if(acquired)lockObj.ReleaseMutex();}
    }
   }
  }catch{if(check)return 1;}
  finally{
   // No approval decisions, transcript, or user content on stdout.
   try{using(var stdout=Console.OpenStandardOutput()){var ok=Encoding.ASCII.GetBytes("{}\n");stdout.Write(ok,0,ok.Length);}}catch{}
  }
  return 0;
 }
 internal static void Signal(string name){
  try{using(var e=EventWaitHandle.OpenExisting(Channel+name))e.Set();}catch(WaitHandleCannotBeOpenedException){}
 }

}

sealed class Desk:Form {
 readonly ComboBox mode=new ComboBox(),rate=new ComboBox();
 readonly CheckBox approval=new CheckBox();
 readonly TextBox input=new TextBox();
 readonly Label status=new Label();
 readonly Timer tick=new Timer{Interval=150};
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Button toggle=new Button();
 readonly Color ink=Color.FromArgb(29,44,78),blue=Color.FromArgb(52,75,169);
 dynamic speaker;
 bool paused;
 string previous="";
 static readonly string[] Modes={"关闭完成播报","仅完成提示","朗读要点（最多 160 字）","朗读回复（最多 1200 字）"};
 T Place<T>(T c,int x,int y,int width,int height)where T:Control{
  c.SetBounds(x,y,width,height);Controls.Add(c);return c;
 }
 Label LabelAt(string t,int x,int y,int w,int h){return Place(new Label{Text=t,TextAlign=ContentAlignment.MiddleLeft,ForeColor=ink},x,y,w,h);}
 Button Cmd(string t,int x,int y,int w,Action action,bool primary=false,Button b=null){
  b=Place(b??new Button(),x,y,w,36);b.Text=t;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
  b.BackColor=primary?blue:Color.FromArgb(226,233,248);b.ForeColor=primary?Color.White:ink;
  b.Click+=delegate{action();};return b;
 }
 public Desk(){
  Local.Read();AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  Font=new Font("Microsoft YaHei UI",10);Text="Fairy  ·  桌面朗读";BackColor=Color.FromArgb(246,248,252);
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;ClientSize=new Size(630,474);StartPosition=FormStartPosition.CenterScreen;
  var title=LabelAt("Fairy   桌面朗读",24,14,320,40);title.Font=new Font("Microsoft YaHei UI",16,FontStyle.Bold);title.ForeColor=blue;
  var mark=LabelAt("本机 ONNX  ·  按需加载",353,20,250,30);mark.TextAlign=ContentAlignment.MiddleRight;
  LabelAt("Codex",24,67,82,32);Place(mode,105,69,260,32);mode.DropDownStyle=ComboBoxStyle.DropDownList;
  mode.Items.AddRange(Modes);mode.SelectedIndex=Local.Mode;
  Place(approval,383,66,220,32);approval.Text="需要工具审批时提醒";approval.Checked=Local.Notify;
  mode.SelectedIndexChanged+=delegate{SaveOptions();};approval.CheckedChanged+=delegate{SaveOptions();};
  LabelAt("长回复会跳过代码块、网址和表格。设置只影响后续的 Codex 播报。",24,100,580,26);
  LabelAt("全局快捷键暂不可用，请将文字粘贴到下方朗读。",24,134,581,26).ForeColor=Color.FromArgb(88,103,126);
  LabelAt("文本试听",24,171,125,30);
  LabelAt("语速",400,170,55,30);Place(rate,458,170,145,32);rate.DropDownStyle=ComboBoxStyle.DropDownList;
  rate.Items.AddRange(new object[]{"慢速","稍慢","正常","稍快","快速"});rate.SelectedIndex=2;
  Place(input,24,209,580,120);input.Multiline=true;input.ScrollBars=ScrollBars.Vertical;input.MaxLength=5000;
  input.Text="主人，测试完成了。请用 Codex 检查第42行代码。";
  Cmd("朗读",24,343,94,()=>Speak(input.Text),true);Cmd("暂停",126,343,87,Pause,false,toggle);
  Cmd("停止",221,343,80,Stop);Cmd("重播",309,343,80,()=>Speak(previous));
  Cmd("收起到托盘",454,343,150,HideTray);
  Place(status,24,388,580,34);status.ForeColor=blue;status.Text="就绪。";
  LabelAt("关闭窗口会退出程序。Codex 钩子独立运行，无需保持窗口打开。",24,424,590,32);
  tick.Tick+=delegate{Poll();};
  tray.Icon=SystemIcons.Application;tray.Text="Fairy 桌面朗读";tray.DoubleClick+=delegate{Restore();};
  tray.ContextMenuStrip=new ContextMenuStrip();
  tray.ContextMenuStrip.Items.Add("打开朗读窗口",null,(a,b)=>Restore());
  tray.ContextMenuStrip.Items.Add("停止朗读",null,(a,b)=>Stop());
  tray.ContextMenuStrip.Items.Add("退出",null,(a,b)=>Close());
  FormClosing+=delegate{End(true);tray.Visible=false;tray.Dispose();};
 }
 void SaveOptions(){
  try{Local.Save(mode.SelectedIndex,approval.Checked);status.Text="已保存 Codex 播报偏好。";}
  catch{status.Text="保存失败，请检查目录权限。";}
 }
 void HideTray(){tray.Visible=true;Hide();}
 void Restore(){Show();WindowState=FormWindowState.Normal;Activate();tray.Visible=false;}
 void Tell(string text){
  status.Text=text;
  if(!Visible&&tray.Visible)tray.ShowBalloonTip(2600,"Fairy",text,ToolTipIcon.Info);
 }
 void End(bool abort){
  tick.Stop();if(speaker!=null){
   if(abort)Local.KillPlayback(speaker,paused);
   Marshal.FinalReleaseComObject(speaker);speaker=null;
  }
  paused=false;toggle.Text="暂停";
 }
 void Stop(){End(true);Local.Signal("_stop");Tell("已停止。");}
 void Pause(){
  if(speaker==null){Local.Signal("_pause");return;}
  try{if(paused)speaker.Resume();else speaker.Pause();paused=!paused;toggle.Text=paused?"继续":"暂停";status.Text=paused?"已暂停。":"正在朗读…";}
  catch{End(true);Tell("语音已结束。");}
 }
 void Speak(string text){
  if(String.IsNullOrWhiteSpace(text)){Tell("还没有可朗读的内容。");return;}
  End(true);
  try{
   previous=text;
   speaker=Local.NewSpeaker();speaker.Rate=(rate.SelectedIndex-2)*2;
   speaker.Speak(text,17);status.Text="正在合成和朗读…";tick.Start();
  }catch{End(true);Tell("无法启动 Fairy。请检查当前用户的 SAPI5 注册。");}
 }
 void Poll(){
  try{if(speaker!=null&&!paused&&speaker.WaitUntilDone(0)){
   int hr=speaker.Status.LastHResult;End(false);Tell(hr<0?"语音生成失败，请检查文字或标记。":"朗读完成。");
  }}catch{End(true);Tell("语音生成中止。");}
 }
 internal void Verify(){
  string summary=Local.Summary("已经完成。"+new string('长',200)+"。需要你确认一下。");
  if(summary.Length>160||!summary.Contains("需要你"))throw new Exception();
  if(Controls.OfType<CheckBox>().Single()!=approval)throw new Exception();
  var note=Controls.OfType<Label>().Single(c=>c.Text.Contains("全局快捷键"));
  if(TextRenderer.MeasureText(note.Text,note.Font).Width>note.Width)throw new Exception();
  if(Local.HookLine("{\"hook_event_name\":\"Stop\",\"last_assistant_message\":\"example\"}",1,false)!=Local.Prompt)throw new Exception();
  if(Local.HookLine("{\"hook_event_name\":\"PermissionRequest\"}",1,false)!="")throw new Exception();
  if(Local.HookLine("{\"hook_event_name\":\"PermissionRequest\"}",0,true)!=Local.Approval)throw new Exception();
  foreach(string trigger in new[]{"manual","auto"})
   if(Local.HookLine("{\"hook_event_name\":\"PostCompact\",\"trigger\":\""+trigger+"\"}",0,false)!=Local.Compact)throw new Exception();
  if(Local.HookLine("{\"hook_event_name\":\"PreCompact\"}",1,true)!="")throw new Exception();
  if(Local.Clean("测试\n~~~\ncode\n~~~\n|abc|def|\nhttps://example.com",160)!="测试")throw new Exception();
  if(Local.Clean("口令 测试\n保留",160)!="保留")throw new Exception();
  if(Local.Clean("样例。"+new string('长',500),160).Length>161)throw new Exception();
  if(Local.HookLine("{\"hook_event_name\":\"Stop\",\"last_assistant_message\":\"只有这句话。\"}",2,false)!="只有这句话。")throw new Exception();
 }
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static int Main(string[] args){
  if(args.Length>0&&args[0]=="--hook")return Local.Hook(false);
  if(args.Length>0&&args[0]=="--hook-test")return Local.Hook(true,args.Length>1?Int32.Parse(args[1]):0);
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length>0&&args[0]=="--check"){
   try{using(var f=new Desk()){
    f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-22000,-22000);f.Opacity=0;f.ShowInTaskbar=false;f.Show();Application.DoEvents();f.Verify();f.PerformLayout();
    if(args.Length>1)using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
     f.FormBorderStyle=FormBorderStyle.None;f.DrawToBitmap(b,f.ClientRectangle);
     using(var file=File.Open(args[1],FileMode.CreateNew))b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
    }
    f.Close();
   }return 0;}catch{return 1;}
  }
  Application.Run(new Desk());return 0;
 }
}
