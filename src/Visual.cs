using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal static class Theme {
    internal static readonly Color Bg=Hex(0x0B101C),Card=Hex(0x131C2C),Edge=Hex(0x253147),Well=Hex(0x1C293E),
        Text=Hex(0xF3F6FF),Muted=Hex(0xA2B3CA), Accent=Hex(0x55E6D0), Rose=Hex(0xFF98B0);
    internal static Color Hex(int n){return Color.FromArgb(255,Color.FromArgb(n));}
    internal static float Scale=1;
    internal static int U(float n){return (int)Math.Round(n*Scale);}
    internal static Font Face(float size,bool bold=false) {
        return new Font("Microsoft YaHei UI",size*Scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    internal static GraphicsPath Shape(RectangleF r,float rad) {
        var path=new GraphicsPath();
        float d=Math.Max(1,Math.Min(rad*2,Math.Min(r.Height,r.Width)));
        path.AddArc(r.Left,r.Top,d,d,180,90); path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
    }
    internal static void Box(Graphics g,RectangleF r,float radius,Color fill,Color edge) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Shape(r,radius))
        using(var b=new SolidBrush(fill))
        using(var pen=new Pen(edge,Math.Max(1,Scale))) {g.FillPath(b,p);if(edge.A!=0)g.DrawPath(pen,p);}
    }
    internal static void Write(Graphics g,string value,Font font,Rectangle r,Color color,bool center=false) {
        TextRenderer.DrawText(g,value,font,r,color,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    internal static void Icon(Graphics g,string name,float x,float y,float side,Color color) {
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(side/24f,side/24f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        using(var b=new SolidBrush(color)){
            switch(name) {
            case "play":g.FillPolygon(b,new[]{new Point(5,2),new Point(22,12),new Point(5,22)});break;
            case "sliders":
                for(int i=0;i<3;i++){int a=i==1?15:8,h=5+7*i;g.DrawLine(p,2,h,a-3,h);g.DrawLine(p,a+3,h,22,h);g.DrawEllipse(p,a-2.5f,h-2.5f,5,5);}break;
            case "display":using(var shape=Shape(new RectangleF(2,3,20,14),2))g.DrawPath(p,shape);g.DrawLine(p,12,18,12,21);g.DrawLine(p,7,21,17,21);break;
            case "folder":g.DrawPolygon(p,new[]{new Point(2,5),new Point(9,5),new Point(11,8),new Point(22,8),new Point(22,20),new Point(2,20)});break;
            case "pulse":g.DrawLines(p,new[]{new Point(1,12),new Point(6,12),new Point(10,3),new Point(14,21),new Point(18,12),new Point(23,12)});break;
            case "save":g.DrawPolygon(p,new[]{new Point(3,3),new Point(16,3),new Point(21,8),new Point(21,21),new Point(3,21)});g.DrawRectangle(p,7,13,10,8);g.DrawLine(p,8,3,8,8);g.DrawLine(p,8,8,14,8);break;
            case "chip":g.DrawRectangle(p,5,5,14,14);g.DrawRectangle(p,9,9,6,6);
                for(int h=8;h<18;h+=4){g.DrawLine(p,h,2,h,5);g.DrawLine(p,h,19,h,22);g.DrawLine(p,2,h,5,h);g.DrawLine(p,19,h,22,h);}break;
            case "heart":g.DrawBeziers(p,new[]{new Point(12,21),new Point(-9,7),new Point(7,-2),new Point(12,7),new Point(17,-2),new Point(33,7),new Point(12,21)});break;
            case "chat":g.DrawBeziers(p,new[]{new Point(5,17),new Point(-6,-1),new Point(28,-2),new Point(21,14),new Point(19,19),new Point(15,19),new Point(10,18)});g.DrawLine(p,10,18,4,21);g.DrawLine(p,4,21,5,17);for(int h=7;h<=17;h+=5)g.FillEllipse(b,h-1,10,2,2);break;
            case "spark":g.DrawPolygon(p,new[]{new Point(10,3),new Point(13,10),new Point(20,13),new Point(13,16),new Point(10,23),new Point(7,16),new Point(1,13),new Point(7,10)});g.DrawLine(p,19,1,19,7);g.DrawLine(p,16,4,22,4);break;
            case "open":g.DrawLine(p,5,19,19,5);g.DrawLine(p,7,5,19,5);g.DrawLine(p,19,5,19,17);break;
            case "file":g.DrawPolygon(p,new[]{new Point(5,2),new Point(14,2),new Point(20,8),new Point(20,22),new Point(5,22)});g.DrawLine(p,9,12,16,12);g.DrawLine(p,9,16,14,16);break;
            case "lock":g.DrawArc(p,7,3,10,12,180,180);g.DrawRectangle(p,5,10,14,11);g.DrawLine(p,12,14,12,17);break;
            case "check":g.DrawLines(p,new[]{new Point(3,12),new Point(9,18),new Point(21,5)});break;
            default:g.DrawLines(p,new[]{new Point(5,9),new Point(12,16),new Point(19,9)});break;
            }
        }
        g.Restore(st);
    }
}
internal sealed class StatusTag:Label {
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);
        Theme.Box(e.Graphics,new RectangleF(1,1,Width-2,Height-2),Height/2,BackColor,Color.Transparent);
        Theme.Write(e.Graphics,Text,Font,ClientRectangle,ForeColor,true);
    }
}
internal sealed class Surface:Panel {
    internal int Divider;
    internal Surface(){BackColor=Theme.Card;DoubleBuffered=true;}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Theme.Bg);
        Theme.Box(g,new RectangleF(1,1,Width-2,Height-2),Theme.U(16),BackColor,Theme.Edge);
        if(Divider>0)using(var p=new Pen(Theme.Edge))g.DrawLine(p,Theme.U(22),Theme.U(Divider),Width-Theme.U(22),Theme.U(Divider));
    }
}

internal sealed class ActionKey:Button {
    internal string Glyph,Kind;
    bool over,down;
    internal ActionKey(string text,string icon="",string kind="normal"){
        Text=text;Glyph=icon;Kind=kind;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        bool hot=Enabled && over, hero=Kind=="hero",link=Kind=="link",a=Kind=="accent";
        Color ink=hero?Theme.Bg:link?Theme.Muted:a?Theme.Accent:Theme.Text;
        Color edge=hot||Focused && ShowFocusCues?Theme.Accent:link?Color.Transparent:a?Theme.Hex(0x275650):Theme.Hex(0x324059);
        var r=new RectangleF(1,1,Width-2,Height-2);
        if(hero){
            using(var path=Theme.Shape(r,Theme.U(13)))
            using(var brush=new LinearGradientBrush(ClientRectangle,Enabled?(hot?Theme.Hex(0x9AFAE3):Theme.Hex(0x67F1D2)):Theme.Hex(0x315956),
                Enabled?Theme.Hex(0x3BD7DB):Theme.Hex(0x284D56),18f))g.FillPath(brush,path);
        } else if(!link)Theme.Box(g,r,Theme.U(9),hot?Theme.Hex(0x2A4055):a?Theme.Hex(0x16363C):Theme.Hex(0x202E43),edge);
        if(hot && link)ink=Theme.Accent;
        if(!Enabled)ink=hero?Theme.Text:Theme.Muted;
        var sf=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        int tw=TextRenderer.MeasureText(g,Text,Font,new Size(int.MaxValue,int.MaxValue),sf).Width;
        int side=Theme.U(hero?21:link?14:17), pad=Glyph==""?0:side+Theme.U(link?4:8);
        int x=Math.Max(2,(Width-tw-pad)/2),y=down?Theme.U(1):0;
        if(pad>0)Theme.Icon(g,Glyph,link?x+tw+Theme.U(4):x,(Height-side)/2+y,side,Enabled && Glyph=="heart"?Theme.Rose:Glyph=="chat"?Theme.Accent:ink);
        Theme.Write(g,Text,Font,new Rectangle(x+(link?0:pad),y,Width-x-(link?0:pad),Height),ink);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),ink,Parent.BackColor);
    }
}

internal sealed class Field:Control {
    internal readonly List<object> Items=new List<object>();
    internal event EventHandler SelectedIndexChanged;
    internal string Caption="";
    internal bool PathMode;
    TextBox edit;
    int selected=-1;
    bool hover;
    ContextMenuStrip drop;
    internal Field(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        TabStop=true;Cursor=Cursors.Hand;BackColor=Theme.Well;ForeColor=Theme.Text;
        AccessibleRole=AccessibleRole.ComboBox;
    }
    internal void EditPath(){
        PathMode=true;TabStop=false;
        edit=new TextBox {Font=Font,ForeColor=Theme.Text,BackColor=BackColor,BorderStyle=BorderStyle.None,AccessibleName="游戏路径"};
        Controls.Add(edit);edit.GotFocus+=delegate{Invalidate();};edit.LostFocus+=delegate{Invalidate();};
        edit.TextChanged+=delegate{base.Text=edit.Text;Invalidate();};
        edit.Validated+=delegate{OnValidated(EventArgs.Empty);};
        edit.KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.Down && Items.Count>0){ShowChoices();e.SuppressKeyPress=true;}};
        LayoutEdit();
    }
    void LayoutEdit(){if(edit!=null)edit.SetBounds(Theme.U(12),(Height-edit.PreferredHeight)/2,Math.Max(10,Width-Theme.U(46)),edit.PreferredHeight);}
    protected override void OnResize(EventArgs e){base.OnResize(e);LayoutEdit();}
    protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(edit!=null)edit.Visible=Enabled;Invalidate();}
    public override string Text {get{return edit==null?base.Text:edit.Text;}set{if(edit!=null)edit.Text=value;else base.Text=value;}}
    internal object SelectedItem {get{return selected>=0 && selected<Items.Count?Items[selected]:null;}set{SelectedIndex=Items.IndexOf(value);}}
    internal int SelectedIndex {
        get{return selected;}
        set{
            if(value< -1 || value>=Items.Count)throw new ArgumentOutOfRangeException();
            bool changed=selected!=value;
            selected=value;
            Text=Convert.ToString(SelectedItem);
            if(edit!=null){edit.SelectionStart=0;edit.SelectionLength=0;}
            Invalidate();
            if(changed&&SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
        }
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnClick(EventArgs e){base.OnClick(e);if(edit!=null&&Items.Count==0){edit.Focus();return;}Focus();ShowChoices();}
    protected override bool IsInputKey(Keys key){return key==Keys.Up||key==Keys.Down||base.IsInputKey(key);}
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter||e.KeyCode==Keys.F4||e.Alt&&e.KeyCode==Keys.Down){ShowChoices();e.Handled=true;}
        else if((e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)&&Items.Count>0){SelectedIndex=Math.Max(0,Math.Min(Items.Count-1,selected+(e.KeyCode==Keys.Up?-1:1)));e.Handled=true;}
        base.OnKeyDown(e);
    }
    void ShowChoices(){
        if(Items.Count==0 || drop!=null)return;
        var menu=CreateMenu();
        drop=menu;
        menu.Closed+=delegate{drop=null;Invalidate();if(IsHandleCreated)BeginInvoke(new Action(menu.Dispose));else menu.Dispose();};
        menu.Show(this,new Point(0,Height+Theme.U(3)));
        if(selected>=0 && selected<menu.Items.Count)menu.Items[selected].Select();
        Invalidate();
    }
    internal ContextMenuStrip CreateMenu(){
        var menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,ShowItemToolTips=true,Font=Font,BackColor=Theme.Well,ForeColor=Theme.Text,Renderer=new MenuSkin(),Padding=new Padding(4)};
        int width=Width+Theme.U(6);
        foreach(var item in Items)width=Math.Max(width,TextRenderer.MeasureText(Convert.ToString(item),Font).Width+Theme.U(64));
        width=Math.Min(width,Screen.FromControl(this).WorkingArea.Width-30);
        menu.MinimumSize=new Size(width+8,0);
        for(int i=0;i<Items.Count;i++){
            int index=i;
            string label=Convert.ToString(Items[i]);
            var option=new ToolStripMenuItem(label.Replace("&","&&")) {AutoSize=false,Size=new Size(width,Theme.U(36)),ForeColor=i==selected?Theme.Accent:Theme.Text,Tag=i==selected,ToolTipText=label};
            option.Click+=delegate {SelectedIndex=index;};
            menu.Items.Add(option);
        }
        return menu;
    }
    protected override void Dispose(bool disposing){
        if(disposing && drop!=null){var menu=drop;drop=null;menu.Dispose();}
        base.Dispose(disposing);
    }
    sealed class MenuSkin:ToolStripProfessionalRenderer{
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Theme.Well);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using(var p=new Pen(Theme.Hex(0x40536E)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var g=e.Graphics;var i=e.Item;
            if(i.Selected)Theme.Box(g,new RectangleF(0,0,i.Width-1,i.Height-1),Theme.U(6),Theme.Hex(0x304159),Color.Transparent);
            if(Equals(i.Tag,true))Theme.Icon(g,"check",Math.Min(i.Width,i.Owner.ClientSize.Width-i.Bounds.Left)-Theme.U(28),(i.Height-Theme.U(16))/2,Theme.U(16),Theme.Accent);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            Theme.Write(e.Graphics,e.Item.Text.Replace("&&","&"),e.Item.Font,new Rectangle(Theme.U(10),0,e.Item.Width-Theme.U(50),e.Item.Height),e.Item.ForeColor);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);
        bool focused=ContainsFocus || drop!=null;
        Theme.Box(g,new RectangleF(1,1,Width-2,Height-2),Theme.U(9),Enabled?BackColor:Theme.Hex(0x192437),
            Enabled&&focused?Theme.Accent:Enabled&&hover?Theme.Hex(0x577294):Theme.Hex(0x304059));
        int left=Theme.U(13);
        if(Caption!=""){
            Theme.Write(g,Caption,Font,new Rectangle(left,0,Theme.U(80),Height),Theme.Muted);left+=Theme.U(79);
        }
        if(!PathMode||!Enabled)Theme.Write(g,Text,Font,new Rectangle(left,0,Width-left-Theme.U(33),Height),Enabled?Theme.Text:Theme.Hex(0xC7D5E9));
        if(!PathMode||Items.Count>0)Theme.Icon(g,Enabled?"down":"lock",Width-Theme.U(28),(Height-Theme.U(17))/2,Theme.U(17),focused?Theme.Accent:Theme.Muted);
    }
}

// Original illustration. Draw at logical size, rasterize once for the active display scale.
internal sealed class Horizon:Control {
    readonly string adapter;
    Bitmap art;
    internal Horizon(string gpu){adapter=gpu;DoubleBuffered=true;TabStop=false;}
    protected override void Dispose(bool disposing){if(disposing && art!=null)art.Dispose();base.Dispose(disposing);}
    static void Palm(Graphics g,float x,float y,float scale,float lean,Color c){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        using(var brush=new SolidBrush(c))
        using(var p=new GraphicsPath()){
            p.AddBezier(-5,140,-4,91,lean-10,40,lean,0);p.AddBezier(lean,0,lean-5,47,9,98,8,140);p.CloseFigure();g.FillPath(brush,p);
            g.TranslateTransform(lean,0);
            var random=new Random(37);
            for(int i=0;i<12;i++){
                float a=i*(float)Math.PI/6,dx=(float)Math.Cos(a)*random.Next(43,77),dy=(float)Math.Sin(a)*37+20;
                float rise=random.Next(16,47);
                using(var stem=new Pen(c,1.6f))g.DrawBezier(stem,0,0,dx*.3f,dy*.3f-rise*.65f,dx*.72f,dy*.72f-rise*.65f,dx,dy);
                for(int j=1;j<27;j++){
                    float t=(float)j/27, px=dx*t,py=dy*t-2*rise*t*(1-t);
                    float l=(float)Math.Sin(t*3.14)*random.Next(7,20);
                    g.FillPolygon(brush,new[]{new PointF(px,py-1),new PointF(px+dx*.048f,py+(dy-2*rise*(1-2*t))*.048f),new PointF(px+dx*.11f+l*.16f,py+l)});
                }
            }
        }
        g.Restore(st);
    }
    static void DrawScene(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var sky=new LinearGradientBrush(new Rectangle(0,0,976,134),Color.Black,Color.Black,90f)){
            sky.InterpolationColors=new ColorBlend{Positions=new[]{0f,.36f,.69f,1f},Colors=new[]{Theme.Hex(0x342B69),Theme.Hex(0x924889),Theme.Hex(0xEB697D),Theme.Hex(0xFFAB75)}};
            g.FillRectangle(sky,0,0,976,134);
        }
        var rng=new Random(56);
        for(int i=0;i<115;i++)using(var dot=new SolidBrush(Color.FromArgb(rng.Next(45,210),Color.White)))g.FillEllipse(dot,rng.Next(400,975),rng.Next(2,57),1.2f,1.2f);
        using(var path=new GraphicsPath()){
            path.AddEllipse(677,-23,246,246);
            using(var glow=new PathGradientBrush(path){CenterColor=Color.FromArgb(195,255,157,95),SurroundColors=new[]{Color.Transparent}})g.FillPath(glow,path);
        }
        using(var sun=new LinearGradientBrush(new Rectangle(0,22,1,112),Theme.Hex(0xFFF1AE),Theme.Hex(0xFF7664),90f)){
            var st=g.Save();using(var circle=new GraphicsPath()){
                circle.AddEllipse(748,25,106,106);g.SetClip(circle);
                g.FillRectangle(sun,746,24,110,48);
                for(int i=0;i<7;i++)g.FillRectangle(sun,746,74+i*9,110,8-i*.82f);
            }g.Restore(st);
        }
        for(int i=0;i<25;i++)using(var haze=new SolidBrush(Color.FromArgb(25,255,198,177)))g.FillEllipse(haze,rng.Next(445,948),rng.Next(45,107),rng.Next(31,136),rng.Next(1,3));
        g.SmoothingMode=SmoothingMode.None;
        for(int layer=0;layer<3;layer++){
            int x=348;
            while(x<980){
                int bw=rng.Next(9,30),h=rng.Next(7,layer==0?60:layer==1?75:34);
                if(Math.Abs(x-791)<54)h=h/3;
                if(x>=625 && x<644)h=93;
                int y=129-h;
                Color baseColor=layer==0?Theme.Hex(0x955277):layer==1?Theme.Hex(0x482F5B):Theme.Hex(0x211F42);
                using(var build=new SolidBrush(baseColor)){
                    g.FillRectangle(build,x,y,bw,h);
                    g.FillRectangle(build,x+3,y-4,bw-7,6);
                    if(h>48)g.FillRectangle(build,x+5,y-12,1,14);
                }
                using(var side=new SolidBrush(Color.FromArgb(58,14,23,60)))g.FillRectangle(side,x,y,bw/3,h);
                using(var rim=new SolidBrush(Color.FromArgb(90,253,150,137)))g.FillRectangle(rim,x+(x<791?bw-1:0),y,1,h);
                if(layer>0){
                    for(int yy=y+4;yy<126;yy+=5)for(int xx=x+3;xx<x+bw-2;xx+=5)
                        if(rng.Next(5)<2)using(var light=new SolidBrush(Color.FromArgb(rng.Next(72,190),rng.Next(4)==1?Theme.Accent:Theme.Hex(0xFFAF97))))g.FillRectangle(light,xx,yy,2,1);
                    if(h>55)using(var light=new SolidBrush(Theme.Rose))g.FillRectangle(light,x+1,y+1,bw-2,1);
                }
                x+=bw+rng.Next(0,5);
            }
        }
        using(var sea=new LinearGradientBrush(new Rectangle(0,126,970,30),Theme.Hex(0x633B69),Theme.Bg,90f))g.FillRectangle(sea,0,126,976,31);
        for(int i=0;i<450;i++){
            int x=rng.Next(460,976),y=rng.Next(126,153);
            using(var b=new SolidBrush(Color.FromArgb(rng.Next(25,115),Math.Abs(x-789)<50?Theme.Hex(0xFF9B70):Theme.Hex(0xAE7EBC))))g.FillRectangle(b,x,y,rng.Next(2,23),1);
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Palm(g,555,71,.72f,-17,Theme.Hex(0x191932));Palm(g,493,32,.99f,17,Theme.Hex(0x17182E));
        Palm(g,874,87,.53f,17,Theme.Hex(0x1E1B34));Palm(g,949,32,1.14f,-33,Theme.Hex(0x101327));
        using(var front=new LinearGradientBrush(new Rectangle(0,0,975,156),Theme.Bg,Color.Transparent,0f)){
            front.InterpolationColors=new ColorBlend { Positions=new[]{0f,.28f,.48f,.68f,1f},Colors=new[]{Theme.Bg,Theme.Hex(0x101528),Color.FromArgb(183,18,21,42),Color.Transparent,Color.Transparent}};
            g.FillRectangle(front,0,0,975,156);
        }
        using(var bottom=new LinearGradientBrush(new Rectangle(0,113,975,44),Color.Transparent,Theme.Bg,90f))g.FillRectangle(bottom,0,113,975,43);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(art==null){
            art=new Bitmap(Width,Height);
            using(var g=Graphics.FromImage(art)){
                g.ScaleTransform(Width/974f,Height/155f);DrawScene(g);
                g.ResetTransform();
                using(var name=new Font("Segoe UI",Theme.U(46),FontStyle.Bold|FontStyle.Italic,GraphicsUnit.Pixel))
                using(var title=Theme.Face(27,true))
                using(var tag=Theme.Face(13,true))
                using(var gpu=Theme.Face(14)){
                    Theme.Write(g,"KIM",name,new Rectangle(Theme.U(31),Theme.U(35),Theme.U(125),Theme.U(60)),Theme.Accent);
                    Theme.Write(g,"GTA6 启动器",title,new Rectangle(Theme.U(141),Theme.U(44),Theme.U(190),Theme.U(48)),Theme.Text);
                    Theme.Box(g,new RectangleF(Theme.U(319),Theme.U(55),Theme.U(65),Theme.U(24)),Theme.U(7),Theme.Hex(0x252D45),Theme.Hex(0x404968));
                    Theme.Write(g,"v1.9.9",tag,new Rectangle(Theme.U(319),Theme.U(55),Theme.U(65),Theme.U(24)),Theme.Hex(0xD3D7FC),true);
                    Theme.Icon(g,"chip",Theme.U(35),Theme.U(102),Theme.U(18),Theme.Muted);
                    Theme.Write(g,adapter,gpu,new Rectangle(Theme.U(61),Theme.U(99),Theme.U(460),Theme.U(24)),Theme.Hex(0xCAD4E6));
                }
            }
        }
        e.Graphics.DrawImageUnscaled(art,0,0);
    }
}
