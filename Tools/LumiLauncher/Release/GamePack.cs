using Lumi.Distribution;
using System.Security.Cryptography;
using ZstdSharp;

internal static class GamePack
{
    internal static Catalog Create(string source,string root,string version,bool publicGame)
    {
        Check.Version(version);
        Check.NoLinks(source);
        Check.NoLinks(root);
        void Save(string key,byte[] bytes)
        {
            var path=Path.Combine(root,key);
            Check.NoLinks(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if(File.Exists(path) && Check.FileSha(path)==Check.Sha(bytes))return;
            using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            file.Write(bytes);
        }
        string relative=Path.GetRelativePath(source,root);
        if (!Path.IsPathRooted(relative) && relative.Split(Path.DirectorySeparatorChar)[0]!="..")
            throw new IOException("Feed must be outside the game folder.");
        var files = new List<GameFile>();
        var pieces = new Dictionary<string,Piece>();
        using var compressor = new Compressor(4);
        byte[] buf = new byte[Check.Chunk];
        foreach(var path in Directory.EnumerateFiles(source, "*", new EnumerationOptions {
            RecurseSubdirectories=true, IgnoreInaccessible=false, AttributesToSkip=FileAttributes.ReparsePoint
        }).Order(StringComparer.Ordinal))
        {
            string rel=Path.GetRelativePath(source,path).Replace('\\','/');
            if (rel.Contains("DoNotShip", StringComparison.OrdinalIgnoreCase) ||
                new[]{".pdb",".mdb",".log",".dmp"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase)) continue;
            Check.Relative(rel);
            if(publicGame && (rel.Split('/').Any(x=>x.StartsWith('.') || x.EndsWith(".dump",StringComparison.OrdinalIgnoreCase) ||
                x.EndsWith(".pfx",StringComparison.OrdinalIgnoreCase) || x.EndsWith(".pem",StringComparison.OrdinalIgnoreCase) ||
                x.EndsWith(".key",StringComparison.OrdinalIgnoreCase) || x.EndsWith(".p12",StringComparison.OrdinalIgnoreCase)) ||
                Path.GetFileName(rel).StartsWith("LumiWorld.Launcher",StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(rel).Equals("LumiWorldSetup.exe",StringComparison.OrdinalIgnoreCase) ||
                rel.EndsWith(".nupkg",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Kiểm tra lại thư mục build, có file không được phát hành: "+rel);
            using var stream=File.OpenRead(path);
            using var whole=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            List<string> ids=[];
            int count;
            while ((count = stream.ReadAtLeast(buf,buf.Length,false))>0)
            {
                var block = buf.AsSpan(0,count);
                whole.AppendData(block);
                string id=Convert.ToHexStringLower(SHA256.HashData(block));
                ids.Add(id);
                if (pieces.ContainsKey(id)) continue;
                byte[] packed=compressor.Wrap(block).ToArray();
                var piece=new Piece(id,Check.Sha(packed),count,packed.Length);
                Save(piece.Key,packed);
                pieces.Add(id,piece);
            }
            files.Add(new(rel,stream.Length,Convert.ToHexStringLower(whole.GetHashAndReset()),ids.ToArray()));
        }
        var catalog=new Catalog(version,files.ToArray(),pieces);
        catalog.Validate();
        var bytes=Check.Encode(catalog);
        if(bytes.Length>32*1024*1024)throw new InvalidDataException("Manifest quá lớn.");
        Save($"manifests/{version}.json",bytes);
        return catalog;
    }
}
