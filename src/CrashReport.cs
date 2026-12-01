using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Xml;

internal static class CrashReport {
    internal const int AccessViolation=unchecked((int)0xC0000005);

    // Event 1000's ProcessId is the faulting program. The event header names the reporter.
    internal static string Match(string xml,int processId,string exe){
        var doc=new XmlDocument { XmlResolver=null };
        doc.LoadXml(xml);
        var fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var data=doc.GetElementsByTagName("Data");
        foreach(XmlElement field in data)
            fields[field.GetAttribute("Name")]=field.InnerText;
        if(fields.Count==1 && fields.ContainsKey("") && data.Count>=11){
            // Older Windows versions emit the same event template without field names.
            fields["ModuleName"]=data[3].InnerText;fields["ExceptionCode"]=data[6].InnerText;
            fields["FaultingOffset"]=data[7].InnerText;fields["ProcessId"]=data[8].InnerText;
            fields["AppPath"]=data[10].InnerText;
        }
        string pid,path,code,module,offset;
        if(!fields.TryGetValue("ProcessId",out pid) || !fields.TryGetValue("AppPath",out path) ||
           !fields.TryGetValue("ExceptionCode",out code) || !fields.TryGetValue("ModuleName",out module) ||
           !fields.TryGetValue("FaultingOffset",out offset))return null;
        uint number;
        bool decimalMatch=UInt32.TryParse(pid,NumberStyles.Integer,CultureInfo.InvariantCulture,out number) && number==(uint)processId;
        string hexPid=pid.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?pid.Substring(2):pid;
        if(!decimalMatch && (!UInt32.TryParse(hexPid,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out number) ||
                             number!=(uint)processId))return null;
        if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path.Substring(4);
        if(!String.Equals(path,exe,StringComparison.OrdinalIgnoreCase) ||
           !String.Equals(code.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?code.Substring(2):code,
                          "c0000005",StringComparison.OrdinalIgnoreCase))return null;
        if(String.IsNullOrWhiteSpace(module) || String.IsNullOrWhiteSpace(offset))return null;
        return "Windows 事件 1000  ·  故障模块 "+module+"  ·  异常偏移 "+
            (offset.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?offset:"0x"+offset);
    }

    internal static void Append(string log,int pid,string exe,DateTime startedUtc){
        const string query="*[System[Provider[@Name='Application Error'] and EventID=1000 and TimeCreated[timediff(@SystemTime) <= 120000]]]";
        try{
            for(int attempt=0;attempt<6;attempt++){
                if(attempt>0)Thread.Sleep(1000);
                using(var reader=new EventLogReader(new EventLogQuery("Application",PathType.LogName,query){ReverseDirection=true})){
                    EventRecord record;
                    while((record=reader.ReadEvent())!=null){
                        using(record){
                            if(!record.TimeCreated.HasValue || record.TimeCreated.Value.ToUniversalTime()<startedUtc.AddSeconds(-2))continue;
                            string result=Match(record.ToXml(),pid,exe);
                            if(result!=null){Runtime.AppendLog(log,result);return;}
                        }
                    }
                }
            }
        }catch(EventLogException ex){Runtime.AppendLog(log,"无法读取 Windows 应用程序日志  ·  "+ex.Message);return;}
        catch(UnauthorizedAccessException){Runtime.AppendLog(log,"Windows 应用程序日志拒绝访问。");return;}
        catch(System.Security.SecurityException){Runtime.AppendLog(log,"当前账户无法读取 Windows 应用程序日志。");return;}
        catch(XmlException){Runtime.AppendLog(log,"Windows 崩溃事件格式无法读取。");return;}
        Runtime.AppendLog(log,"Windows 尚未记录与本次运行器匹配的崩溃事件（1000）。");
    }
}
