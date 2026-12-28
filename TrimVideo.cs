using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Globalization;
using System.Text.RegularExpressions;

class TrimVideo : Form {
    PictureBox screen;
    TrackBar timeline;
    NumericUpDown start,end;
    Button open,save,markIn,markOut;
    Label info,position;
    Timer debounce=new Timer{Interval=140};
    string file;
    int length,revision;
    bool working,closing;
    Process preview,job;
    object gate=new object();
    Color green=Color.FromArgb(118,235,191);
    T Add<T>(T c,int x,int y,int w,int h,string text) where T:Control {
        c.SetBounds(x,y,w,h); c.Text=text; Controls.Add(c);return c;
    }
    Button ButtonAt(string name,int x,int y,int w,EventHandler click){
        var b=Add(new Button{FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(49,62,81),Cursor=Cursors.Hand},x,y,w,38,name);
        b.FlatAppearance.BorderSize=0;b.Click+=click;return b;
    }
    NumericUpDown TimeField(int x){
        var n=Add(new NumericUpDown{DecimalPlaces=3,Increment=0.1M,ThousandsSeparator=false},x,552,144,32,"");
        n.ValueChanged+=delegate{if(!working && length>0){Seek((int)(n.Value*1000)); UpdateRange();}};
        return n;
    }
    public TrimVideo(){
        Text="Slate Trim";
        Font=new Font("Segoe UI",11);
        BackColor=Color.FromArgb(20,27,39);ForeColor=Color.White;
        ClientSize=new Size(780,665);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Add(new Label{Font=new Font("Segoe UI",20,FontStyle.Bold)},21,12,300,46,"Slate Trim");
        open=ButtonAt("Open video",620,16,136,Choose);
        screen=Add(new PictureBox{BackColor=Color.Black,SizeMode=PictureBoxSizeMode.Zoom},24,68,732,380,"");
        timeline=Add(new TrackBar{TickStyle=TickStyle.None,AutoSize=false},18,458,744,34,"");
        timeline.ValueChanged+=delegate{Schedule();};
        position=Add(new Label{ForeColor=green},24,496,730,28,"Open a video or drop it here");
        markIn=ButtonAt("Set start (s)",24,545,124,delegate{start.Value=timeline.Value/1000M;});
        start=TimeField(160);
        markOut=ButtonAt("Set end (s)",476,545,124,delegate{end.Value=timeline.Value/1000M;});
        end=TimeField(612);
        info=Add(new Label{AutoEllipsis=true},24,610,515,32,"Drag the timeline to preview a frame.");
        save=ButtonAt("Save clip",578,602,178,Export);
        save.BackColor=green;save.ForeColor=BackColor;
        debounce.Tick+=delegate{debounce.Stop();ShowFrame();};
        AllowDrop=true;
        DragEnter+=(s,e)=>{if(!working && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{var paths=(string[])e.Data.GetData(DataFormats.FileDrop);if(!working && paths.Length==1 && File.Exists(paths[0]))LoadVideo(paths[0]);};
        FormClosing+=(s,e)=>{
            closing=true;CancelPreview();
            lock(gate){Kill(job);}
            if(working)e.Cancel=true;
        };
        Busy(false);
    }
    void Busy(bool value){
        working=value; open.Enabled=!value;
        timeline.Enabled=start.Enabled=end.Enabled=markIn.Enabled=markOut.Enabled=!value && length>0;
        save.Enabled=timeline.Enabled && start.Value<end.Value;
    }
    void UpdateRange(){
        save.Enabled=!working && start.Value<end.Value;
        info.Text=save.Enabled?"Clip length   "+Clock((int)((end.Value-start.Value)*1000)):"End must be after start.";
    }
    static string Clock(int ms){return TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss\.fff");}
    static string Seconds(int ms){return (ms/1000M).ToString(CultureInfo.InvariantCulture);}
    void Choose(object sender,EventArgs e){
        using(var d=new OpenFileDialog{Filter="Video files|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.hevc;*.265;*.m4v|All files|*.*"})
            if(d.ShowDialog()==DialogResult.OK)LoadVideo(d.FileName);
    }
    static void Kill(Process p){if(p!=null)try{p.Kill();}catch(InvalidOperationException){}}
    void CancelPreview(){revision++;debounce.Stop();Kill(preview);preview=null;}
    void Seek(int ms){timeline.Value=Math.Min(length,ms);Schedule();}
    void Schedule(){
        CancelPreview();
        if(length==0 || working)return;
        position.Text=Clock(timeline.Value)+"   /   "+Clock(length);
        debounce.Start();
    }
    static Process Create(string args,bool pipe){
        return new Process{StartInfo=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe"),"-nostdin -hide_banner "+args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=pipe}};
    }
    string Input(int ms){
        string input="-fflags +genpts -i \""+file+"\" ";
        string seek="-ss "+Seconds(ms)+" ";
        return raw?input+seek:seek+input;
    }
    bool raw;
    async void ShowFrame(){
        int id=revision;
        int ms=Math.Min(timeline.Value,Math.Max(0,length-100));
        using(var p=Create("-v error "+Input(ms)+"-map 0:V:0 -frames:v 1 -vf scale=732:380:force_original_aspect_ratio=decrease -f image2pipe -c:v png pipe:1",true)){
            try{
                p.Start();preview=p;p.BeginErrorReadLine();
                using(var data=new MemoryStream()){
                    await p.StandardOutput.BaseStream.CopyToAsync(data);
                    if(id!=revision)return;
                    data.Position=0;
                    using(var frame=Image.FromStream(data)){
                        var old=screen.Image;screen.Image=new Bitmap(frame);if(old!=null)old.Dispose();
                    }
                }
            }catch(Exception){if(id==revision)position.Text=Clock(timeline.Value)+"   Preview unavailable";}
            finally{if(preview==p)preview=null;}
        }
    }
    string Run(string args,bool probe){
        using(var p=Create(args,false)){
            lock(gate){if(closing)throw new OperationCanceledException();p.Start();job=p;}
            try{
                string log=p.StandardError.ReadToEnd();p.WaitForExit();
                if(!probe && p.ExitCode!=0)throw new IOException(log.Length>1200?log.Substring(log.Length-1200):log);
                return log;
            }finally{lock(gate){job=null;}}
        }
    }
    public int Probe(string path){
        file=path;
        string meta=Run("-i \""+file+"\"",true);
        if(!meta.Contains("Video:"))throw new IOException("Could not read a video track.");
        var match=Regex.Match(meta,@"Duration: (\d+:\d+:\d+\.\d+)");
        raw=!match.Success;
        if(raw){
            string scan=Run("-v error -nostats -progress pipe:2 -fflags +genpts -i \""+file+"\" -map 0:V:0 -an -f null -",false);
            var times=Regex.Matches(scan,@"out_time=(\d+:\d+:\d+\.\d+)");
            if(times.Count==0)throw new IOException("No video duration available.");
            match=times[times.Count-1];
        }
        int ms=checked((int)TimeSpan.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture).TotalMilliseconds);
        if(ms<=0)throw new IOException("No video duration available.");
        return ms;
    }
    async void LoadVideo(string path){
        CancelPreview();Busy(true);length=0;
        if(screen.Image!=null){screen.Image.Dispose();screen.Image=null;}
        info.Text="Reading video...";position.Text=Path.GetFileName(path);
        try{
            length=await Task.Run(()=>Probe(path));
            timeline.Maximum=length;timeline.SmallChange=40;timeline.LargeChange=1000;
            start.Maximum=end.Maximum=length/1000M;start.Value=0;end.Value=end.Maximum;
            Text="Slate Trim  |  "+Path.GetFileName(path);
        }catch(Exception ex){info.Text=ex.Message;}
        finally{Busy(false);if(closing)Close();else if(length>0){Seek(0);UpdateRange();}}
    }
    public void Cut(string output,int from,int to){
        string temp=Path.Combine(Path.GetDirectoryName(output),Guid.NewGuid()+".partial.mp4");
        try{
            Run("-v error -n "+Input(from)+"-t "+Seconds(to-from)+" -map 0:V:0 -map 0:a? -vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -c:v libx264 -pix_fmt yuv420p -preset fast -crf 18 -c:a aac -b:a 192k -movflags +faststart \""+temp+"\"",false);
            lock(gate){if(!closing)File.Move(temp,output);}
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    async void Export(object sender,EventArgs e){
        string output;
        using(var d=new SaveFileDialog{Filter="MP4 video|*.mp4",InitialDirectory=Path.GetDirectoryName(file),FileName=Path.GetFileNameWithoutExtension(file)+"-clip.mp4",OverwritePrompt=false}){
            if(d.ShowDialog()!=DialogResult.OK)return;
            output=d.FileName;
        }
        if(File.Exists(output)||!output.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)){MessageBox.Show("Choose an unused .mp4 filename.");return;}
        int from=(int)(start.Value*1000),to=(int)(end.Value*1000);
        CancelPreview();Busy(true);info.Text="Saving clip...";
        try{await Task.Run(()=>Cut(output,from,to));info.Text="Saved   "+Path.GetFileName(output);}
        catch(Exception ex){info.Text="Export failed";if(!closing)MessageBox.Show(ex.Message);}
        finally{Busy(false);if(closing)Close();}
    }
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new TrimVideo());}
}
