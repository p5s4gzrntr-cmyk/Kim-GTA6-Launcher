using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class MandyDialog : Form {
    readonly TextBox profile=new TextBox(), install=new TextBox(), python=new TextBox();
    readonly Label status=new Label { AutoEllipsis=true, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft };
    readonly Button play=new Button { Text="启动曼迪专用环境", AutoSize=true };
    bool busy;

    internal MandyDialog() {
        Text="Project Mandy · 曼迪换装"; Font=new Font("Microsoft YaHei UI",10);
        StartPosition=FormStartPosition.CenterParent; ShowInTaskbar=false; MinimizeBox=false; MaximizeBox=false;
        ClientSize=new Size(620,326); MinimumSize=new Size(580,365); AutoScaleMode=AutoScaleMode.Dpi;
        var pane=new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(16), ColumnCount=3, RowCount=6 };
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foreach(int height in new[]{62,38,38,38,60,48})pane.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        Controls.Add(pane);
        var intro=new Label {Text="保留露西亚的剧情身份和操作。此预览使用专用运行器和存档副本。进游戏按 F4 → Character（角色）→ Use Mandy（使用曼迪外观）。",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        pane.Controls.Add(intro,0,0);pane.SetColumnSpan(intro,3);
        AddRow(pane,1,"专用配置",profile,delegate {
            using(var pick=new OpenFileDialog{Title="选择 Project Mandy 已验证的运行配置",Filter="Project Mandy 配置 (*.json)|*.json"}){
                if(pick.ShowDialog(this)==DialogResult.OK)profile.Text=pick.FileName;
            }
        });
        AddRow(pane,2,"源码或安装目录",install,delegate {
            using(var pick=new FolderBrowserDialog{Description="选择含 tools\\project_mandy.py 的已配置目录",ShowNewFolderButton=false}){
                if(pick.ShowDialog(this)==DialogResult.OK)install.Text=pick.SelectedPath;
            }
        });
        AddRow(pane,3,"Python 3.10+",python,delegate {
            using(var pick=new OpenFileDialog{Title="选择本机 Python 解释器",Filter="Python 解释器|python.exe;py.exe"}){
                if(pick.ShowDialog(this)==DialogResult.OK)python.Text=pick.FileName;
            }
        });
        pane.Controls.Add(status,0,4);pane.SetColumnSpan(status,3);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        var export=new Button{Text="导出配套源码 ZIP",AutoSize=true};
        actions.Controls.Add(play);actions.Controls.Add(export);pane.Controls.Add(actions,0,5);pane.SetColumnSpan(actions,3);
        using(var keys=Registry.CurrentUser.OpenSubKey(@"Software\PortPilot\ProjectMandy")){
            profile.Text=keys==null?"":Convert.ToString(keys.GetValue("Profile",""));
            install.Text=keys==null?"":Convert.ToString(keys.GetValue("Install",""));
            python.Text=keys==null?"":Convert.ToString(keys.GetValue("Python",""));
        }
        if(profile.Text.Length==0 && File.Exists(MandyRuntime.ProfileDefault))profile.Text=MandyRuntime.ProfileDefault;
        if(python.Text.Length==0)python.Text=MandyRuntime.FindPython();
        foreach(var box in new[]{profile,install,python})box.TextChanged+=delegate{RefreshStatus();};
        RefreshStatus();
        export.Click+=async delegate {
            using(var pick=new SaveFileDialog{Filter="配套源码包 (*.zip)|*.zip",FileName=MandyRuntime.Source,OverwritePrompt=true}){
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                string dest=pick.FileName;export.Enabled=false;
                try{
                    await Task.Run(()=>MandyRuntime.ExportSource(dest));
                    if(!IsDisposed)status.Text="已导出配套源码 ZIP。安装说明位于压缩包的 docs/GETTING_STARTED.md。";
                }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,Text);}
                finally{if(!IsDisposed)export.Enabled=true;}
            }
        };
        play.Click+=async delegate {
            string cfg=profile.Text.Trim(),dir=install.Text.Trim(),exe=python.Text.Trim();
            busy=true;play.Enabled=false;foreach(var box in new[]{profile,install,python})box.Enabled=false;
            status.Text="正在校验专用环境、复制存档并启动…";
            try{
                string message=await Task.Run(()=>MandyRuntime.Launch(exe,dir,cfg));
                using(var keys=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot\ProjectMandy")){
                    keys.SetValue("Profile",cfg);keys.SetValue("Install",dir);keys.SetValue("Python",exe);
                }
                if(!IsDisposed)status.Text=message;
            }catch(Exception ex){if(!IsDisposed){status.Text="专用环境启动失败";MessageBox.Show(this,ex.Message,Text);}}
            finally{busy=false;if(!IsDisposed){foreach(var box in new[]{profile,install,python})box.Enabled=true;play.Enabled=true;}}
        };
    }
    void AddRow(TableLayoutPanel pane,int row,string title,TextBox box,Action browse) {
        pane.Controls.Add(new Label{Text=title,AutoSize=true,Anchor=AnchorStyles.Left},0,row);
        box.Dock=DockStyle.Fill;box.Margin=new Padding(4,4,6,0);pane.Controls.Add(box,1,row);
        var choose=new Button{Text="选择…",AutoSize=true,Anchor=AnchorStyles.Top};
        choose.Click+=delegate{if(!busy)browse();};pane.Controls.Add(choose,2,row);
    }
    void RefreshStatus() {
        if(busy)return;
        string issue;
        try{
            issue=MandyRuntime.CheckProfile(profile.Text.Trim());
            if(issue==null && !(String.IsNullOrWhiteSpace(install.Text) && MandyRuntime.UsesStockLayout(profile.Text.Trim())) && !MandyRuntime.HasEntry(install.Text.Trim()))
                issue="请选择本机已配置的 Project Mandy 源码目录，默认配置位置可直接用内置源码。";
            if(issue==null && !File.Exists(python.Text.Trim()))issue="请选择本机 Python 3.10 或以上版本的解释器。";
        }catch(Exception){issue="暂时无法读取所选配置或安装目录。";}
        play.Enabled=issue==null;
        status.Text=issue??"已找到配置和组件，启动时由 Project Mandy 核验文件与存档。";
    }
}
