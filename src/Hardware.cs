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
    public string Recommended {
        get {
            if(Vendor==0x10de && Gpu.IndexOf("RTX",StringComparison.OrdinalIgnoreCase)>=0)return "VIctory-NVIDIA";
            if(Vendor==0x1002 && (Gpu.IndexOf("7900 XTX",StringComparison.OrdinalIgnoreCase)>=0 ||
                Gpu.IndexOf("9070 XT",StringComparison.OrdinalIgnoreCase)>=0))return "Belobug";
            if(Vendor==0x1002 && VramGiB>=20)return "DexNom";
            if(VramGiB>=7 && VramGiB<=16.5)return "Uilian";
            return "VIctory";
        }
    }
    public string Reason {
        get {
            string reason;
            switch(Recommended) {
                case "VIctory-NVIDIA": reason="检测到 GeForce RTX，可使用此分支的 DLSS。";break;
                case "Belobug": reason="Belobug 针对这款 Radeon 显卡做过优化或实测。";break;
                case "DexNom": reason="检测到大显存 Radeon，可优先尝试此分支的 FSR 配置。";break;
                case "Uilian": reason="此分支有按显存容量调整的资源预算。";break;
                default: reason="使用通用后端作为起点，当前显卡的实玩表现需要实测。";break;
            }
            return reason+(Ram>0 && Ram/1073741824.0<31?" 系统内存低于 32 GB，重场景可能出现换页。":"");
        }
    }
}
