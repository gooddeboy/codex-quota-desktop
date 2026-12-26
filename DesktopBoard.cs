using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

class QuotaBoard : Form {
 static string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string root=Path.Combine(local,"CodexQuotaBoard","profiles");
 static string exe;
 static string FindCli(){
  string dir=Path.Combine(local,"OpenAI","Codex","bin");
  if(Directory.Exists(dir)){
   var file=Directory.GetFiles(dir,"codex.exe",SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
   if(file!=null)return file;
  }
  throw new Exception("找不到 Codex CLI，请检查桌面版安装。");
 }
 static ProcessStartInfo StartInfo(string home,string args,bool quiet){
  var s=new ProcessStartInfo(exe,args);
  s.UseShellExecute=false;s.CreateNoWindow=quiet;
  s.WorkingDirectory=home;s.EnvironmentVariables["CODEX_HOME"]=home;
  foreach(string key in new[]{"OPENAI_API_KEY","CODEX_API_KEY","CODEX_ACCESS_TOKEN","CODEX_AUTH_TOKEN","CODEX_SQLITE_HOME","CODEX_THREAD_ID","CODEX_SESSION_ID"})s.EnvironmentVariables.Remove(key);
  if(quiet){s.RedirectStandardInput=s.RedirectStandardOutput=s.RedirectStandardError=true;s.StandardOutputEncoding=Encoding.UTF8;}
  return s;
 }
 static object Get(Map m,string key){object v;return m!=null&&m.TryGetValue(key,out v)?v:null;}
 static Map Obj(Map m,string key){return Get(m,key) as Map;}
 static Map Call(Process p,int id,string method,object args){
  var json=new JavaScriptSerializer();
  p.StandardInput.WriteLine(json.Serialize(new{id,method,@params=args}));
  string line;
  while((line=p.StandardOutput.ReadLine())!=null){
   var m=json.Deserialize<Map>(line);
   if(Convert.ToString(Get(m,"id"))!=id.ToString()||m.ContainsKey("method"))continue;
   if(m.ContainsKey("error")){
    var msg=Convert.ToString(Get(Obj(m,"error"),"message"));
    throw new Exception(msg.Contains("401")?"登录已失效":msg.Contains("429")?"查询过于频繁":"查询失败，请检查网络或登录");
   }
   return Obj(m,"result");
  }
  throw new Exception("CLI 已退出");
 }
 class Profile{
  public string home,name,email="",plan="",state="等待查询",stamp="—";
  public Map five,week;
  public bool busy;
  public Profile(string path,string label){home=path;name=label;}
  public void ReadLimits(Map data){
   var bucket=Obj(Obj(data,"rateLimitsByLimitId"),"codex")??Obj(data,"rateLimits");
   five=week=null;
   foreach(var key in new[]{"primary","secondary"}){
    var w=Obj(bucket,key);
    int mins=Convert.ToInt32(Get(w,"windowDurationMins"));
    if(mins==300)five=w;
    if(mins==10080)week=w;
   }
   var allowed=Get(data,"ordinaryUsageAllowed");
   state=allowed==null?"可用性未确认":(bool)allowed?"常规用量可用":"常规用量受限";
   stamp=DateTime.Now.ToString("HH:mm:ss");
  }
  public void Identify(){Query(true);} public void Query(bool identityOnly=false){
   five=week=null;email=plan="";stamp="—";
   try{
    using(var p=Process.Start(StartInfo(home,"app-server",true))){
     p.BeginErrorReadLine();
     using(var timer=new System.Threading.Timer(_=>{try{p.Kill();}catch{}},null,30000,-1)){
      try{
       Call(p,1,"initialize",new{clientInfo=new{name="quota_board",title="Quota Board",version="1.0"}});
       p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
       var a=Obj(Call(p,2,"account/read",new{refreshToken=false}),"account");
       if(a==null){state="未登录";return;}
       email=Convert.ToString(Get(a,"email"));plan=Convert.ToString(Get(a,"planType"));
       if(email==""){state="需要 ChatGPT 登录";return;}
       if(identityOnly)return;ReadLimits(Call(p,3,"account/rateLimits/read",new{excludeResetCreditDetails=true}));
      }finally{
       try{p.StandardInput.Close();if(!p.WaitForExit(1500))p.Kill();}catch{}
      }
     }
    }
   }catch(Exception e){state=e.Message;five=week=null;}
  }
 }
 static string Percent(Map w){
  if(Get(w,"usedPercent")==null)return "—";
  return Math.Max(0,100-Convert.ToDouble(w["usedPercent"])).ToString("0.#")+"%";
 }
 static string Reset(Map w){
  if(Get(w,"resetsAt")==null)return "—";
  var t=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToInt64(w["resetsAt"]));
  var d=t-DateTime.UtcNow;
  if(d.TotalSeconds<=0)return "已到点，待确认";
  return t.ToLocalTime().ToString("MM/dd HH:mm")+"  ·  "+(d.TotalDays>=1?(int)d.TotalDays+"天":"")+d.Hours+"时"+d.Minutes+"分";
 }
 DataGridView grid=new DataGridView();
 Label info=new Label();
 FlowLayoutPanel actions=new FlowLayoutPanel();
 System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
 DateTime next=DateTime.Now;
 bool polling;
 
 Profile Selected {get{return grid.CurrentRow==null?null:grid.CurrentRow.Tag as Profile;}}
 void ButtonFor(string text,Action act,bool accent){
  Button b=new Button{Text=text,AutoSize=true,Height=36,FlatStyle=FlatStyle.Flat,BackColor=accent?Color.Teal:Color.White,ForeColor=accent?Color.White:Color.FromArgb(28,52,69),Margin=new Padding(0,0,10,0)};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(s,e)=>{try{act();}catch(Exception x){MessageBox.Show(x.Message);}};
  actions.Controls.Add(b);
 }
 Profile Add(string home,string name){
  var a=new Profile(home,name);
  var row=grid.Rows[grid.Rows.Add(name)];row.Tag=a;row.Height=54;
  grid.CurrentCell=row.Cells[0];return a;
 }
 void PaintRows(){
  foreach(DataGridViewRow r in grid.Rows){
   var a=(Profile)r.Tag;
   if(a.busy){r.Cells[6].Value="处理中…";continue;}
   r.SetValues((a.name=="默认账号"?"桌面默认":a.name)+(a.plan==""?"":"  /  "+a.plan),a.email==""?"—":a.email,Percent(a.five),Reset(a.five),Percent(a.week),Reset(a.week),a.state,a.stamp);
   foreach(int n in new[]{2,4})r.Cells[n].Style.ForeColor=(string)r.Cells[n].Value=="0%"?Color.Firebrick:Color.Teal;
  }
 }
 async Task RefreshOne(Profile a){
  if(a==null||a.busy)return;
  a.busy=true;PaintRows();await Task.Run(()=>a.Query());a.busy=false;
  if(!IsDisposed)PaintRows();
 }
 async void RefreshAll(){
  if(polling)return;polling=true;
  var accounts=grid.Rows.Cast<DataGridViewRow>().Select(r=>(Profile)r.Tag).ToArray();
  foreach(var a in accounts){if(IsDisposed)return;await RefreshOne(a);}
  polling=false;next=DateTime.Now.AddMinutes(5);
 }
 async void Auth(Profile a,bool logout){
  if(a==null||a.busy)return;
  if(grid.Rows.Cast<DataGridViewRow>().Any(r=>((Profile)r.Tag).busy)){MessageBox.Show("请等当前查询或登录完成。");return;}
  if(a.name=="默认账号"){MessageBox.Show("默认账号由原 Codex 管理。请用「添加账号」建立独立登录。");return;}
  if(logout&&MessageBox.Show("退出 "+a.name+" 的本地登录？该账号的历史记录会保留。","确认退出",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  a.busy=true;PaintRows();
  try{
   using(var p=Process.Start(StartInfo(a.home,logout?"logout":"login",false))){
    await Task.Run(()=>p.WaitForExit());
    if(!IsDisposed&&p.ExitCode!=0)MessageBox.Show("操作未完成，请重试并查看登录窗口。");
   }
  }catch(Exception e){MessageBox.Show(e.Message);}
  a.busy=false;if(!IsDisposed)await RefreshOne(a);
 }
 void NewProfile(){
  if(grid.Rows.Cast<DataGridViewRow>().Any(r=>((Profile)r.Tag).busy)){MessageBox.Show("请等当前查询或登录完成。");return;}
  int n=1;while(Directory.Exists(Path.Combine(root,n.ToString())))n++;
  string home=Directory.CreateDirectory(Path.Combine(root,n.ToString())).FullName;
  Auth(Add(home,"账号 "+n),false);
 }
 static string Cache(string dir){return Path.Combine(dir,"auth.json");}
 static string Pending(string dir){return Path.Combine(dir,"quota-swap.pending");}
 static void CheckPath(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持链接目录或链接文件。");
 }
 static void Recover(string current,string other){
  string backup=Pending(other),target=Cache(other),active=Cache(current);
  if(!File.Exists(backup))return;
  CheckPath(current);CheckPath(other);CheckPath(backup);
  if(File.Exists(active)&&!File.Exists(target))File.Move(backup,target);
  else if(!File.Exists(active)&&File.Exists(target))File.Move(backup,active);
  else throw new IOException("登录缓存出现冲突，已停止。请保留 "+backup+" 并检查两个账号。");
 }
 static void Swap(string current,string other){
  string active=Cache(current),target=Cache(other),backup=Pending(other);
  if(File.Exists(backup))throw new IOException("存在未完成的切换，请重新打开看板。");
  foreach(var path in new[]{current,other,active,target})CheckPath(path);
  if(!String.Equals(Path.GetPathRoot(active),Path.GetPathRoot(target),StringComparison.OrdinalIgnoreCase))throw new IOException("账号目录需要位于同一磁盘。");
  try{File.Replace(target,active,backup);File.Move(backup,target);}
  catch{Recover(current,other);throw;}
 }
 static bool Running(){
  foreach(string name in new[]{"ChatGPT","Codex","CodexQuota"}){
   foreach(var p in Process.GetProcessesByName(name))using(p){
    if(p.Id!=Process.GetCurrentProcess().Id&&p.SessionId==Process.GetCurrentProcess().SessionId&&!p.HasExited)return true;
   }
  }
  return false;
 }
 static void OpenDesktop(){
  Process.Start(new ProcessStartInfo("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App"){UseShellExecute=true});
 }
 bool switching,verifying; protected override void OnFormClosing(FormClosingEventArgs e){if(verifying&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;return;}base.OnFormClosing(e);}
 async void SwitchDesktop(){
  Profile a=Selected;
  if(switching||a==null)return;
  if(polling||grid.Rows.Cast<DataGridViewRow>().Any(r=>((Profile)r.Tag).busy)){MessageBox.Show("正在查询或登录，请稍后再试。");return;}
  if(a.name=="默认账号"){try{OpenDesktop();}catch(Exception e){MessageBox.Show(e.Message);}return;}
  var current=grid.Rows.Cast<DataGridViewRow>().Select(r=>(Profile)r.Tag).FirstOrDefault(x=>x.name=="默认账号");
  if(current==null||String.IsNullOrEmpty(a.email)||String.IsNullOrEmpty(current.email)){MessageBox.Show("请确认两个账号均已登录，然后刷新。");return;}
  switching=true;actions.Enabled=false;tick.Stop();
  string from=current.email,to=a.email;
  bool changed=false;
  try{
   if(MessageBox.Show(this,"切换到 "+to+"？\r\n\r\n请先保存工作并正常退出桌面端（含托盘）、其他 Codex 终端和旧版看板。点确定后最多等待 3 分钟。\r\n\r\n将交换两份本地 auth.json，原账号 "+from+" 会移到所选行。共用默认登录的其他工具也会切换。请只在你自己的可信账号间使用。","切换桌面账号",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
   var until=DateTime.UtcNow.AddMinutes(3);
   while(Running()){
    info.Text="等待退出 ChatGPT 桌面端、Codex 终端和旧版看板…  关闭此窗口可取消。";
    await Task.Delay(1000);
    if(IsDisposed)return;
    if(DateTime.UtcNow>=until)throw new Exception("等待超时，未切换。请检查托盘及其他 Codex 进程。");
   }
   info.Text="正在核对两个本地账号…";
   await Task.WhenAll(Task.Run(()=>current.Identify()),Task.Run(()=>a.Identify()));
   if(IsDisposed)return;
   if(current.email!=from||a.email!=to||Running())throw new Exception("登录状态或进程发生变化，已取消。请刷新后重试。");
   verifying=true;Swap(current.home,a.home);changed=true;
   try{
    info.Text="已交换登录缓存，正在核对账号，请稍候…"; await Task.WhenAll(Task.Run(()=>current.Identify()),Task.Run(()=>a.Identify()));
    if(current.email!=to||a.email!=from)throw new Exception("账号校验未通过。");
   }catch{
    if(!Running()){Swap(current.home,a.home);changed=false;throw new Exception("账号校验失败，已交换回原位置。");}
    throw;
   }
   OpenDesktop();
   MessageBox.Show(this,"已核对默认登录为 "+to+"。请在桌面版头像菜单确认。若桌面版仍显示原账号，请勿发送消息，可退出后选回 "+from+"。","本地切换完成");
  }catch(Exception e){MessageBox.Show((changed?"本地登录已交换，请检查默认账号。\r\n":"")+e.Message);}
  finally{verifying=false;if(!IsDisposed){switching=false;actions.Enabled=true;Footer();tick.Start();RefreshAll();}}
 }

 QuotaBoard(){
  Text="Codex   /   桌面账号管理器";Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(241,246,248);
  ClientSize=new Size(1170,500);MinimumSize=new Size(950,400);StartPosition=FormStartPosition.CenterScreen;
  Padding=new Padding(22);
  var header=new Label{Text="桌面账号     /     Codex",Font=new Font(Font.FontFamily,18,FontStyle.Bold),Height=56,Dock=DockStyle.Top,ForeColor=Color.FromArgb(24,48,63)};
  actions.Dock=DockStyle.Top;actions.Height=54;
  ButtonFor(" ＋ 添加账号 ",NewProfile,true);
  ButtonFor(" 刷新全部 ",RefreshAll,false);
  ButtonFor(" 重新登录 ",()=>Auth(Selected,false),false);
  ButtonFor(" 切换到此账号 ",SwitchDesktop,true); ButtonFor(" 打开桌面版 ",OpenDesktop,false);  ButtonFor(" 退出所选账号 ",()=>Auth(Selected,true),false);
  grid.Dock=DockStyle.Fill;grid.ReadOnly=true;grid.AllowUserToAddRows=grid.AllowUserToDeleteRows=grid.RowHeadersVisible=grid.MultiSelect=grid.EnableHeadersVisualStyles=false;
  grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.None;
  grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;grid.GridColor=BackColor;
  grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(32,57,72);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersHeight=42;
  grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(217,242,238);grid.DefaultCellStyle.SelectionForeColor=Color.Black;
  grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
  int i=0;foreach(string h in new[]{"账号 / 套餐","登录邮箱","5h 剩余","5h 重置 · 倒计时","周剩余","周重置 · 倒计时","常规用量","查询时间"}){
   var c=grid.Columns[grid.Columns.Add("c"+i,h)];c.SortMode=DataGridViewColumnSortMode.NotSortable;c.FillWeight=new int[]{125,200,78,192,72,192,158,90}[i++];c.MinimumWidth=(int)(c.FillWeight*.87);
  }
  info.Dock=DockStyle.Bottom;info.Height=68;info.Padding=new Padding(0,12,0,0);Footer();
  Controls.AddRange(new Control[]{grid,actions,header,info});
  string home=Environment.GetEnvironmentVariable("CODEX_HOME");
  if(String.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
  if(Directory.Exists(home))Add(home,"默认账号");
  Directory.CreateDirectory(root);
  foreach(string path in Directory.GetDirectories(root)){
   int num;if(int.TryParse(Path.GetFileName(path),out num)&&num>0){if(File.Exists(Pending(path))){if(Running())throw new IOException("请先退出桌面端和 Codex 进程，再重新打开看板以恢复登录缓存。");Recover(home,path);}Add(path,"账号 "+num);}
  }
  if(grid.Rows.Count>0)grid.CurrentCell=grid.Rows[0].Cells[0];
  tick.Interval=10000;tick.Tick+=(s,e)=>{PaintRows();if(DateTime.Now>=next)RefreshAll();};
  Shown+=(s,e)=>{tick.Start();RefreshAll();};
 }
 void Footer(){info.Text="选中邮箱后点击「切换到此账号」。切换时请正常退出桌面端，原账号将移到所选行。只交换登录缓存，不移动项目或聊天。\r\n每 5 分钟刷新  ·  本地时间  ·  — 表示未返回数据  ·  重置后以重新查询为准  ·  桌面实际登录请在头像菜单核对";}
 [STAThread] static int Main(string[] args){
  try{
   exe=FindCli();
   Application.EnableVisualStyles();
   using(var mutex=new System.Threading.Mutex(false,@"Local\CodexQuotaDesktopV2")){bool acquired;try{acquired=mutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}if(!acquired){MessageBox.Show("桌面账号管理器已打开。");return 0;}Application.Run(new QuotaBoard());}return 0;
  }catch(Exception e){if(args.Length==0)MessageBox.Show(e.Message);else Console.WriteLine(e.Message);return 2;}
 }
}



