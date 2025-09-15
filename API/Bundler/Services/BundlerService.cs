
using System.IO.Compression;
using System.Text.Json;
using LibGit2Sharp;

namespace Bundler.Services;

public class BundlerService
{
    public MergeResult ApplyBundle(string bundleZipPath, string targetBranch = "main")
    {
        var result = new MergeResult();

        string tempDir = Path.Combine(Path.GetTempPath(), "bundle-" + Guid.NewGuid());
        ZipFile.ExtractToDirectory(bundleZipPath, tempDir);

        string metaJson = File.ReadAllText(Path.Combine(tempDir, "meta.json"));
        var meta = JsonSerializer.Deserialize<BundleMeta>(metaJson)!;

        using var repo = new Repository("_centralRepoPath");

        // Checkout target branch
        Commands.Checkout(repo, targetBranch);

        // Get base commit
        var baseCommit = repo.Lookup<Commit>(meta.BaseCommit);
        var head = repo.Head.Tip;

        // --- Conflict Detection ---
        var upstreamChanges = repo.Diff.Compare<TreeChanges>(baseCommit.Tree, head.Tree);

        var vendorFiles = Directory.Exists(Path.Combine(tempDir, "files"))
            ? Directory.GetFiles(Path.Combine(tempDir, "files"), "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(Path.Combine(tempDir, "files"), f))
                .ToList()
            : new List<string>();

        var conflictFiles = upstreamChanges
            .Select(c => c.Path)
            .Intersect(vendorFiles.Concat(meta.DeletedFiles ?? new List<string>()))
            .ToList();

        if (conflictFiles.Any())
        {
            result.Success = false;
            result.Message = "Merge conflict detected. Please pull latest and resolve.";
            result.Conflicts = conflictFiles;
            return result;
        }

        // --- Apply new/modified files ---
        foreach (var file in vendorFiles)
        {
            string srcFile = Path.Combine(tempDir, "files", file);
            string destPath = Path.Combine(repo.Info.WorkingDirectory, file);
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            File.Copy(srcFile, destPath, overwrite: true);
            Commands.Stage(repo, file);
        }

        // --- Apply deletions ---
        if (meta.DeletedFiles != null)
        {
            foreach (var delFile in meta.DeletedFiles)
            {
                string destPath = Path.Combine(repo.Info.WorkingDirectory, delFile);
                if (File.Exists(destPath))
                {
                    File.Delete(destPath);
                    Commands.Stage(repo, delFile);
                }
            }
        }

        // --- Commit ---
        var author = new Signature(meta.Author.Name, meta.Author.Email, meta.Author.When);
        var committer = new Signature("Central Server", "noreply@org.com", DateTimeOffset.Now);

        repo.Commit($"Vendor merge: {meta.HeadCommit}", author, committer);

        result.Success = true;
        result.Message = "Changes committed successfully.";
        return result;
    }

}

public class MergeResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<string> Conflicts { get; set; } = new();
}


public class BundleMeta
{
    public string Repository { get; set; } = "";
    public string Branch { get; set; } = "";
    public string BaseCommit { get; set; } = "";
    public string HeadCommit { get; set; } = "";
    public AuthorInfo Author { get; set; } = new();
    public List<string> DeletedFiles { get; set; } = new();
}

public class AuthorInfo
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTimeOffset When { get; set; }
}
