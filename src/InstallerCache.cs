using System.IO;
using System.Text.RegularExpressions;

namespace ThreadView;
internal static class InstallerCache {
    sealed record Package(Version Version,FileInfo Setup,FileInfo Signature);
    static bool Plain(FileSystemInfo f)=>f.Exists&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint);
    static List<Package> Candidates(string? prepared){
        var packages=new List<Package>();
        try{
            var root=new DirectoryInfo(Path.Combine(Site.Root,"Updates"));
            if(!Plain(root)||!Plain(root.Parent!))return [];
            foreach(var dir in root.EnumerateDirectories()){
                if(!Plain(dir)||!Guid.TryParseExact(dir.Name,"N",out _))continue;
                foreach(var setup in dir.EnumerateFiles("ThreadView-Setup-*.exe")){
                    var match=Regex.Match(setup.Name,@"^ThreadView-Setup-([0-9]+\.[0-9]+\.[0-9]+)\.exe$");
                    if(!match.Success||!Version.TryParse(match.Groups[1].Value,out var v)||v>=ReleaseUpdater.Current)continue;
                    var sig=new FileInfo(setup.FullName+".sig");
                    if(Plain(setup)&&Plain(sig))packages.Add(new(v,setup,sig));
                }
            }
            var rollback=packages.MaxBy(p=>p.Version);
            return packages.Where(p=>p.Version!=rollback?.Version&&
                !string.Equals(p.Setup.FullName,prepared,StringComparison.OrdinalIgnoreCase)).ToList();
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return [];}
    }
    internal static long Bytes(string? prepared){
        try{return Candidates(prepared).Sum(p=>p.Setup.Length+p.Signature.Length);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return 0;}
    }
    internal static void Clean(string? prepared){
        foreach(var p in Candidates(prepared)){
            try{
                var dir=p.Setup.Directory!;
                if(!Plain(dir)||!Plain(dir.Parent!)||!Plain(dir.Parent!.Parent!))continue;
                p.Setup.Delete();p.Signature.Delete();
                dir.Delete(false); // Only remove the directory if it is now empty.
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){continue;}
        }
    }
}
