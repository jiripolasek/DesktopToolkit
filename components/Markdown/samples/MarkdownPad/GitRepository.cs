// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.IO;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

/// <summary>Finds the local clone that contains a document, so root-relative links resolve like on GitHub.</summary>
internal sealed record GitRepository(string Root, string? Branch)
{
    internal string Name => Path.GetFileName(this.Root.TrimEnd(Path.DirectorySeparatorChar));

    internal static GitRepository? Find(string filePath)
    {
        for (var directory = new FileInfo(filePath).Directory; directory is not null; directory = directory.Parent)
        {
            var git = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(git))
            {
                return new(directory.FullName, ReadBranch(git));
            }

            if (File.Exists(git))
            {
                // A worktree or submodule stores "gitdir: <path>" in a .git file.
                var line = SafeRead(git)?.Trim();
                var target = line is not null && line.StartsWith("gitdir:", StringComparison.Ordinal) ? line[7..].Trim() : null;
                if (target is not null && !Path.IsPathRooted(target))
                {
                    target = Path.GetFullPath(Path.Combine(directory.FullName, target));
                }

                return new(directory.FullName, target is null ? null : ReadBranch(target));
            }
        }

        return null;
    }

    private static string? ReadBranch(string gitDirectory)
    {
        var head = SafeRead(Path.Combine(gitDirectory, "HEAD"))?.Trim();
        if (head is null)
        {
            return null;
        }

        const string prefix = "ref: refs/heads/";
        return head.StartsWith(prefix, StringComparison.Ordinal) ? head[prefix.Length..] : head.Length >= 7 ? head[..7] : head;
    }

    private static string? SafeRead(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
