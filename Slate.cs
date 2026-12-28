using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Globalization;
using System.Text.RegularExpressions;

using System.Collections.Generic;
using System.Linq;

partial class Slate : Form {
    Color mint = Color.FromArgb(111,235,191);
    Color muted = Color.FromArgb(176,189,207);

    T Put<T>(T c,int x,int y,int w,int h,string text) where T:Control {
        c.SetBounds(x,y,w,h);
        c.Text=text;
        Controls.Add(c);
        return c;
    }
    Label Caption(string text,int x,int y,int width) {
        return Put(new Label{ForeColor=muted,AutoEllipsis=true},x,y,width,26,text);
    }
    Button ActionButton(string text,int x,int y,int width,EventHandler click) {
        var b=Put(new Button{FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(50,63,82),Cursor=Cursors.Hand},x,y,width,40,text);
        b.FlatAppearance.BorderSize=0;
        b.Click+=click;
        return b;
    }
    class Item {
        public string source,output,error;
        public ListViewItem row;
        public int percent;
        public string State {get{return row.SubItems[2].Text;}set{row.SubItems[2].Text=value;}}
        public bool Pending {get{return State=="Queued";}}
        public bool Retryable {get{return State=="Failed" || State=="Cancelled";}}
    }
    List<Item> items=new List<Item>();
    ListView queue;
    ComboBox encoder,quality,speed,format,parallel;
    Button add,remove,clear,change,run,pause,stop,retry;
    Label status,detail;
    Panel bar;
    bool busy,paused,closing;
    readonly Queue<Item> batch=new Queue<Item>();
    int running;
    string folder;
    ComboBox Choice(string title,int x,int width,params string[] options){
        Caption(title,x,366,width);
        var c=Put(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat},x,393,width,32,"");
        c.Items.AddRange(options);c.SelectedIndex=0;return c;
    }
    public Slate(){
        Text="Slate  |  HEVC converter";
        Font=new Font("Segoe UI",10);
        BackColor=Color.FromArgb(20,27,39);ForeColor=Color.White;
        ClientSize=new Size(956,610);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Put(new Label{Font=new Font("Segoe UI",21,FontStyle.Bold)},24,17,370,52,"Convert to HEVC");
        clear=ActionButton("Clear finished",482,22,148,delegate{RemoveWhere(i=>i.State=="Saved");});
        remove=ActionButton("Remove",642,22,116,delegate{RemoveWhere(i=>i.row.Selected);});
        add=ActionButton("+ Add MP4s",770,22,158,Choose);
        queue=Put(new ListView{View=View.Details,FullRowSelect=true,HideSelection=false,ShowItemToolTips=true,
            BackColor=Color.FromArgb(31,42,59),ForeColor=Color.White,BorderStyle=BorderStyle.None},28,82,900,232,"");
        queue.Columns.Add("Source",245);queue.Columns.Add("Output",248);
        queue.Columns.Add("Status",147);queue.Columns.Add("Encoder",122);queue.Columns.Add("Progress",102);
        queue.SelectedIndexChanged+=delegate{if(run!=null)RefreshControls();};
        queue.DoubleClick+=delegate{
            if(queue.SelectedItems.Count==0)return;
            var i=(Item)queue.SelectedItems[0].Tag;
            if(i.error!=null)MessageBox.Show(this,i.error,"Conversion failed");
            else if(!busy && i.State!="Saved")Rename(i);
            else MessageBox.Show(this,i.output,"Output path");
        };
        detail=Caption("Drop MP4 files here or use Add MP4s.",28,327,900);
        encoder=Choice("Encoder",28,205,"Auto (prefer NVIDIA)","NVIDIA NVENC","CPU (x265)");
        quality=Choice("Quality",247,148,"Smaller file","Balanced","High quality");quality.SelectedIndex=1;
        speed=Choice("Speed",409,130,"Very fast","Fast","Medium","Slow");speed.SelectedIndex=1;
        format=Choice("Output",553,218,".hevc  /  Video only",".mp4  /  Keep audio");
        parallel=Choice("Concurrent files",785,143,"1","2","3","4");
        format.SelectedIndexChanged+=delegate{Plan();};
        change=ActionButton("Output folder",28,440,148,Folder);
        status=Caption("",194,451,730);
        var track=Put(new Panel{BackColor=Color.FromArgb(50,63,82)},28,501,900,6,"");
        bar=new Panel{BackColor=mint,Width=0,Height=track.Height};track.Controls.Add(bar);
        retry=ActionButton("Retry failed / cancelled",28,535,202,delegate{BeginBatch(true);});
        pause=ActionButton("Pause queue",413,535,151,delegate{paused=!paused;Pump();});
        stop=ActionButton("Cancel all",576,535,140,delegate{CancelAll();});
        run=ActionButton("Convert queue",728,535,200,delegate{BeginBatch(false);});
        run.BackColor=mint;run.ForeColor=BackColor;
        AllowDrop=true;
        DragEnter+=(s,e)=>{if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{if(!busy)AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));};
        FormClosing+=(s,e)=>{if(busy){e.Cancel=true;closing=true;CancelAll();}};
        RefreshControls();
    }
    void Choose(object sender,EventArgs e){
        using(var d=new OpenFileDialog{Filter="MP4 videos|*.mp4",Multiselect=true})
            if(d.ShowDialog()==DialogResult.OK)AddFiles(d.FileNames);
    }
    void Folder(object sender,EventArgs e){
        if(folder!=null){folder=null;Plan();return;}
        using(var d=new FolderBrowserDialog{Description="Choose a folder for all unfinished videos"})
            if(d.ShowDialog()==DialogResult.OK){folder=d.SelectedPath;Plan();}
    }
    string Extension {get{return format.SelectedIndex==0?".hevc":".mp4";}}
    void Rename(Item i){
        using(var d=new SaveFileDialog{Filter="Video|*"+Extension,FileName=Path.GetFileName(i.output),InitialDirectory=Path.GetDirectoryName(i.output),OverwritePrompt=false})
            if(d.ShowDialog()==DialogResult.OK){
                if(!d.FileName.EndsWith(Extension,StringComparison.OrdinalIgnoreCase)||File.Exists(d.FileName)||items.Any(j=>j!=i && String.Equals(j.output,d.FileName,StringComparison.OrdinalIgnoreCase))){
                    MessageBox.Show("Choose an unused "+Extension+" filename.");return;
                }
                SetOutput(i,d.FileName);
            }
    }
    void AddFiles(string[] files){
        foreach(var path in files){
            if(!File.Exists(path)||!path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)||items.Any(i=>String.Equals(i.source,path,StringComparison.OrdinalIgnoreCase)))continue;
            var item=new Item{source=path,row=new ListViewItem(new[]{Path.GetFileName(path),"","Queued","-","0%"})};
            item.row.Tag=item;queue.Items.Add(item.row);items.Add(item);
        }
        Plan(false);
    }
    void RemoveWhere(Func<Item,bool> match){
        foreach(var i in items.Where(match).ToArray()){items.Remove(i);i.row.Remove();}
        RefreshControls();
    }
    void SetOutput(Item i,string path){
        i.output=path;i.row.SubItems[1].Text=Path.GetFileName(path);i.row.ToolTipText=i.source+"\n"+path;
    }
    void Plan(bool reset=true){
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var i in items){
            if(i.State=="Saved" || (!reset && i.output!=null && !File.Exists(i.output)))used.Add(i.output);
        }
        foreach(var i in items){
            if(i.State=="Saved" || (!reset && i.output!=null && !File.Exists(i.output)))continue;
            string stem=Path.Combine(folder??Path.GetDirectoryName(i.source),Path.GetFileNameWithoutExtension(i.source)+(Extension==".mp4"?"-hevc":""));
            string path=stem+Extension;
            for(int n=2;File.Exists(path)||used.Contains(path);n++)path=stem+"-"+n+Extension;
            used.Add(path);SetOutput(i,path);
        }
        RefreshControls();
    }
    void RefreshControls(){
        add.Enabled=change.Enabled=encoder.Enabled=quality.Enabled=speed.Enabled=format.Enabled=parallel.Enabled=!busy;
        remove.Enabled=!busy && queue.SelectedItems.Count>0;
        clear.Enabled=!busy && items.Any(i=>i.State=="Saved");
        run.Enabled=!busy && items.Any(i=>i.Pending);
        retry.Enabled=!busy && items.Any(i=>i.Retryable);
        pause.Enabled=busy && !cancel && batch.Count>0;
        pause.Text=paused?"Resume queue":"Pause queue";
        stop.Enabled=busy && !cancel;
        change.Text=folder==null?"Output folder":"Reset folder";
        detail.Text=items.Count==0?"Drop MP4 files here or use Add MP4s.":folder??"Save beside each original. Double-click a row to rename its output or view error details.";
        Summary();
    }
    void Summary(){
        int pct=items.Count==0?0:items.Sum(i=>i.percent)/items.Count;
        bar.Width=bar.Parent.Width*pct/100;
        status.Text=(busy?(cancel?"Stopping":paused?"Paused after active files":"Converting"):"Queue")+"   "+pct+"%   |   "+running+" active   "+items.Count(i=>i.Pending)+" queued   "+items.Count(i=>i.State=="Saved")+" saved   "+items.Count(i=>i.State=="Failed")+" failed   "+items.Count(i=>i.State=="Cancelled")+" cancelled";
    }
    void BeginBatch(bool again){
        if(busy)return;
        foreach(var i in items.Where(x=>again?x.Retryable:x.Pending)){
            i.State="Queued";i.percent=0;i.row.SubItems[4].Text="0%";i.error=null;
            batch.Enqueue(i);
        }
        cancel=false;paused=false;busy=true;Plan(false);Pump();
    }
    void Pump(){
        while(!paused && !cancel && running<=parallel.SelectedIndex){
            if(batch.Count==0)break;
            var i=batch.Dequeue();
            running++;i.State="Encoding";ProcessItem(i);
        }
        if(running==0 && batch.Count==0){
            busy=false;paused=false;
            if(closing){BeginInvoke(new Action(Close));return;}
        }
        RefreshControls();
    }
    void CancelAll(){
        lock(gate){
            cancel=true;
            foreach(var p in active)try{p.Kill();}catch(InvalidOperationException){}
        }
        while(batch.Count>0)batch.Dequeue().State="Cancelled";
        Pump();
    }
    async void ProcessItem(Item i){
        int q=28-quality.SelectedIndex*4,s=speed.SelectedIndex,mode=encoder.SelectedIndex;
        try{
            for(int device=mode==2?1:0;device<=1;device++){
                bool gpu=device==0;
                i.row.SubItems[3].Text=gpu?"NVENC":"x265";
                var progress=new Progress<int>(v=>{
                    if(i.State!="Encoding" || cancel)return;
                    i.percent=v;i.row.SubItems[4].Text=v+"%";Summary();
                });
                try{
                    bool saved=await Task.Run(()=>Encode(i.source,i.output,q,s,gpu,progress));
                    i.State=saved?"Saved":"Cancelled";
                    if(saved){i.percent=100;i.row.SubItems[4].Text="100%";}
                    break;
                }catch(EncoderException){if(!gpu || mode!=0 || cancel)throw;}
            }
        }catch(Exception ex){i.State=cancel?"Cancelled":"Failed";if(!cancel)i.error=ex.Message;}
        running--;Pump();
    }
    class EncoderException:IOException{public EncoderException(string message):base(message){}}
    volatile bool cancel;
    readonly object gate=new object();
    readonly HashSet<Process> active=new HashSet<Process>();
    bool Encode(string input,string output,int q,int speedIndex,bool gpu,IProgress<int> progress){
        string temp=Path.Combine(Path.GetDirectoryName(output),Guid.NewGuid()+".partial"+Path.GetExtension(output));
        string codec=gpu?"hevc_nvenc -preset "+new[]{"p3","p5","p6","p7"}[speedIndex]+" -rc vbr -cq "+q+" -b:v 0":
            "libx265 -preset "+new[]{"veryfast","fast","medium","slow"}[speedIndex]+" -crf "+q;
        string args="-nostdin -hide_banner -nostats -progress pipe:2 -n -i \""+input+"\" -map 0:V:0 -c:v "+codec+(output.EndsWith(".hevc",StringComparison.OrdinalIgnoreCase)?" -an -f hevc":" -map 0:a? -tag:v hvc1 -c:a copy -movflags +faststart")+" \""+temp+"\"";
        using(var p=new Process()) {
            p.StartInfo=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            try {
                lock(gate){if(cancel)return false;p.Start();active.Add(p);}
                string line,log="";
                TimeSpan duration=TimeSpan.Zero,elapsed;
                while((line=p.StandardError.ReadLine())!=null) {
                    var match=Regex.Match(line,@"Duration: (\d+:\d+:\d+\.\d+)");
                    if(match.Success)TimeSpan.TryParse(match.Groups[1].Value,CultureInfo.InvariantCulture,out duration);
                    if(line.StartsWith("out_time=") && duration.TotalSeconds>0 && TimeSpan.TryParse(line.Substring(9),CultureInfo.InvariantCulture,out elapsed))
                        progress.Report((int)Math.Max(0,Math.Min(99,100*elapsed.TotalSeconds/duration.TotalSeconds)));
                    log+=line+Environment.NewLine;
                    if(log.Length>1600)log=log.Substring(log.Length-1600);
                }
                p.WaitForExit();
                lock(gate){
                    active.Remove(p);
                    if(cancel)return false;
                    if(p.ExitCode!=0)throw new EncoderException(log);
                    File.Move(temp,output);return true;
                }
            } finally {
                lock(gate){active.Remove(p);}
                if(File.Exists(temp))File.Delete(temp);
            }
        }
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        Application.Run(new Slate());
    }
}
