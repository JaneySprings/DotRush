using DotRush.Common.Extensions;
using DotRush.Common.InteropV2;
using DotRush.Common.Logging;
using DotRush.Common.MSBuild;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.MSBuild;

namespace DotRush.Roslyn.Workspaces.Extensions;

public static class WorkspaceExtensions {
    private static readonly string[] sourceCodeExtensions = { ".cs", ".cake" /* .fs .vb */};
    private static readonly string[] additionalDocumentExtensions = { ".xaml", /* maybe '.razor' ? */};
    private static readonly string[] compilerGeneratedExtensions = { ".g.cs", ".sg.cs" };
    private static readonly string[] projectFileExtensions = { ".csproj", /* fsproj vbproj */};
    private static readonly string[] solutionFileExtensions = { ".sln", ".slnf", ".slnx" };

    public static bool IsSourceCodeDocument(string filePath) {
        return !IsCompilerGeneratedDocument(filePath) && sourceCodeExtensions.Any(it => Path.GetExtension(filePath).Equals(it, StringComparison.OrdinalIgnoreCase));
    }
    public static bool IsAdditionalDocument(string filePath) {
        return additionalDocumentExtensions.Any(it => Path.GetExtension(filePath).Equals(it, StringComparison.OrdinalIgnoreCase));
    }
    public static bool IsRelevantDocument(string filePath) {
        return IsSourceCodeDocument(filePath) || IsAdditionalDocument(filePath);
    }
    public static bool IsProjectFile(string filePath) {
        return projectFileExtensions.Any(it => Path.GetExtension(filePath).Equals(it, StringComparison.OrdinalIgnoreCase));
    }
    public static bool IsSolutionFile(string filePath) {
        return solutionFileExtensions.Any(it => Path.GetExtension(filePath).Equals(it, StringComparison.OrdinalIgnoreCase));
    }
    public static bool IsCompilerGeneratedDocument(string filePath) {
        return compilerGeneratedExtensions.Any(it => filePath.EndsWith(it, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<ProjectId> GetProjectIdsMayContainsFilePath(this Solution solution, string documentPath) {
        var projects = solution.Projects.Where(p => PathExtensions.StartsWith(documentPath, Path.GetDirectoryName(p.FilePath) + Path.DirectorySeparatorChar)).ToList();
        if (projects.Count == 0 || string.IsNullOrEmpty(documentPath))
            return Enumerable.Empty<ProjectId>();
        if (projects.Count == 1)
            return projects.Select(p => p.Id);

        var directoryInfo = new DirectoryInfo(Path.GetDirectoryName(documentPath)!);
        while (directoryInfo != null) {
            var filteredProjects = projects.Where(p => p.Documents.Any(d => PathExtensions.StartsWith(d.FilePath, directoryInfo.FullName))).ToList();
            if (filteredProjects.Count != 0)
                return filteredProjects.Select(p => p.Id);

            directoryInfo = directoryInfo.Parent;
        }

        return Enumerable.Empty<ProjectId>();
    }

    public static IEnumerable<DocumentId> GetDocumentIdsWithFilePathV2(this Solution solution, string? filePath) {
        return solution.Projects.SelectMany(it => it.GetDocumentIdsWithFilePath(filePath));
    }
    public static IEnumerable<DocumentId> GetAdditionalDocumentIdsWithFilePathV2(this Solution solution, string? filePath) {
        return solution.Projects.SelectMany(it => it.GetAdditionalDocumentIdsWithFilePath(filePath));
    }
    public static IEnumerable<Document> GetDocumentsWithDirectoryPath(this Solution solution, string? filePath) {
        return solution.Projects.SelectMany(it => it.GetDocumentsWithDirectoryPath(filePath));
    }
    public static IEnumerable<TextDocument> GetAdditionalDocumentsWithDirectoryPath(this Solution solution, string? filePath) {
        return solution.Projects.SelectMany(it => it.GetAdditionalDocumentsWithDirectoryPath(filePath));
    }
    public static Document[] GetDocuments(this Solution solution, IEnumerable<DocumentId>? documentIds) {
        if (documentIds == null || !documentIds.Any())
            return Array.Empty<Document>();

        return documentIds.Select(documentId => solution.GetDocument(documentId)).OfType<Document>().ToArray();
    }
    public static AdditionalDocument[] GetAdditionalDocuments(this Solution solution, IEnumerable<DocumentId>? documentIds) {
        if (documentIds == null || !documentIds.Any())
            return Array.Empty<AdditionalDocument>();

        return documentIds.Select(documentId => solution.GetAdditionalDocument(documentId)).OfType<AdditionalDocument>().ToArray();
    }

    public static async Task<ProcessResult> RestoreProjectAsync(this MSBuildWorkspace _, string projectPath, IDictionary<string, string> properties, CancellationToken cancellationToken) {
        var processInfo = ProcessRunner.CreateProcess(MSBuildLocator.GetMuxerPath(), new Common.Interop.ProcessArgumentBuilder()
            .Append("restore").AppendQuoted(projectPath)
            .Append(properties, kvp => string.IsNullOrEmpty(kvp.Value) ? kvp.Key : $"-p:{kvp.Key}={kvp.Value}")
            .Append("-nodeReuse:false")
            .ToString(), captureOutput: true, displayWindow: false, cancellationToken: cancellationToken
        );

        var restoreResult = await processInfo.Task;
        if (restoreResult.ExitCode != 0) {
            foreach (var line in restoreResult.OutputLines)
                CurrentSessionLogger.Error(line);
            foreach (var line in restoreResult.ErrorLines)
                CurrentSessionLogger.Error(line);
        }

        return restoreResult;
    }
    public static Solution WithShadowCopiedAnalyzerReferences(this Solution solution, IAnalyzerAssemblyLoader analyzerLoader) {
        var updatedSolution = solution;
        foreach (var project in solution.Projects) {
            var fileReferences = project.AnalyzerReferences.OfType<AnalyzerFileReference>().ToArray();
            if (fileReferences.Length == 0)
                continue;

            foreach (var fileReference in fileReferences)
                analyzerLoader.AddDependencyLocation(fileReference.FullPath);

            var updatedReferences = project.AnalyzerReferences
                .Select(reference => reference is AnalyzerFileReference fileReference
                    ? new AnalyzerFileReference(fileReference.FullPath, analyzerLoader)
                    : reference)
                .ToArray();

            updatedSolution = project.WithAnalyzerReferences(updatedReferences).Solution;
        }
        return updatedSolution;
    }
}
