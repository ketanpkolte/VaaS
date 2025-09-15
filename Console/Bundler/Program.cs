using System.IO.Compression;
using System.Text.Json;
using LibGit2Sharp;

class Program
{
    static void Main(string[] args)
    {
        string centralRepoPath = @"C:\\Repos\\OrgCentral";   // your central repo
        string bundlePath = @"C:\\Bundles\\changes.zip";     // uploaded vendor bundle

        var merger = new BundlePackager(centralRepoPath);
        merger.CreateBundle(bundlePath, "main");
    }
}

public class BundlePackager
{
    private readonly Repository _repo;

    public BundlePackager(string repoPath)
    {
        _repo = new Repository(repoPath);
    }

    public void CreateBundle(string baseCommitSha, string outputZipPath)
    {
        var headCommit = _repo.Head.Tip;
        var baseCommit = _repo.Lookup<Commit>(baseCommitSha);

        if (baseCommit == null)
            throw new ArgumentException($"Base commit {baseCommitSha} not found");

        var changes = _repo.Diff.Compare<TreeChanges>(baseCommit.Tree, headCommit.Tree);

        var meta = new
        {
            Repository = Path.GetFileNameWithoutExtension(_repo.Info.Path.TrimEnd(Path.DirectorySeparatorChar)),
            Branch = _repo.Head.FriendlyName,
            BaseCommit = baseCommit.Sha,
            HeadCommit = headCommit.Sha,
            Author = new
            {
                headCommit.Author.Name,
                headCommit.Author.Email,
                headCommit.Author.When
            },
            DeletedFiles = changes
                .Where(c => c.Status == ChangeKind.Deleted)
                .Select(c => c.Path)
                .ToList()
        };

        string metaJson = JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true });

        using (var fs = new FileStream(outputZipPath, FileMode.Create))
        using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            // meta.json
            var metaEntry = archive.CreateEntry("meta.json");
            using (var writer = new StreamWriter(metaEntry.Open()))
                writer.Write(metaJson);

            // changed files (skip deletions)
            foreach (var change in changes.Where(c => c.Status != ChangeKind.Deleted))
            {
                string filePath = Path.Combine(_repo.Info.WorkingDirectory, change.Path);
                if (File.Exists(filePath))
                {
                    var fileEntry = archive.CreateEntry($"files/{change.Path}");
                    using var entryStream = fileEntry.Open();
                    using var fileStream = File.OpenRead(filePath);
                    fileStream.CopyTo(entryStream);
                }
            }
        }

        Console.WriteLine($"Bundle created: {outputZipPath}");
    }

}

