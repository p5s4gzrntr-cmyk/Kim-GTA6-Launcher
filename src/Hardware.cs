using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;
internal sealed class Hardware {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Adapter { [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name; public uint Vendor,Device,Sub,Revision; public UIntPtr Video,System,Shared; public long Luid; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] class Memory { public uint Length=64,Load; public ulong Total,Free,Page,PageFree,Virtual,VirtualFree,Extended; }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out]Memory data);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumCard(IntPtr factory,uint index,out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr adapter,out Adapter data);
    static Delegate Method(IntPtr obj,int index,Type type){return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size),type);}
    public string Cpu="未知 CPU",Gpu="未检测到独立显卡";public ulong Video,Ram;public uint Vendor;
    public Hardware(){
        Cpu=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",Cpu)).Trim();
        var mem=new Memory();if(GlobalMemoryStatusEx(mem)) Ram=mem.Total;
        IntPtr factory=IntPtr.Zero;var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        try{if(CreateDXGIFactory1(ref iid,out factory)<0)return;
            var enumerate=(EnumCard)Method(factory,12,typeof(EnumCard));
            for(uint i=0;i<64;i++){IntPtr a;if(enumerate(factory,i,out a)<0)break;
                try{Adapter d;if(((Describe)Method(a,10,typeof(Describe)))(a,out d)>=0 && (d.Flags&2)==0 &&(Vendor==0||d.Video.ToUInt64()>Video)){Gpu=d.Name;Vendor=d.Vendor;Video=d.Video.ToUInt64();}}
                finally{Marshal.Release(a);}
            }
        }catch(ExternalException){}finally{if(factory!=IntPtr.Zero)Marshal.Release(factory);}
    }
    public double VramGiB{get{return Video/1073741824.0;}}
    public int Threads=Environment.ProcessorCount;
    public bool SupportedRadeon {
        get { return Vendor==0x1002 && System.Text.RegularExpressions.Regex.IsMatch(Gpu,@"\bRX\s*[679]\d{3}(?!\d)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant); }
    }
    public string Recommended { get { return SupportedRadeon ? Runtime.AmdProfile : Runtime.NvidiaProfile; } }
    public string Reason {
        get {
            bool rtx=Vendor==0x10de && Gpu.IndexOf("RTX",StringComparison.OrdinalIgnoreCase)>=0;
            string reason;
            if(SupportedRadeon){
                reason="检测到 Radeon RX，推荐 VIctory-AMD，按显存选择画质。";
                if(Video>0 && Math.Round(VramGiB)<8)reason+=" 此版本要求至少 8 GB 显存。";
            }else if(rtx){
                reason="检测到 GeForce RTX，推荐 NVIDIA 28.03，可在 F1 菜单调整 DLSS。";
            }else{
                reason="可手动选择运行项目。AMD 版面向 Radeon RX 6000、7000 和 9000 系列。";
            }
            return reason+(Ram>0 && Ram/1073741824.0<31?" 系统内存低于 32 GB，重场景可能出现换页。":"");
        }
    }
}
