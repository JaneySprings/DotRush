using System.Collections.ObjectModel;
using DotRush.Common;
using DotRush.Common.Extensions;
using DotRush.Common.InteropV2;
using DotRush.Common.Logging;
using DotRush.Roslyn.Workspaces.Components;
using DotRush.Roslyn.Workspaces.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace DotRush.Roslyn.Workspaces;

public abstract class ProjectsController {
    protected WorkspaceProgressHandler ProgressHandler { get; } = new WorkspaceProgressHandler();

    protected abstract ReadOnlyDictionary<string, string> WorkspaceProperties { get; }
    protected abstract bool RestoreProjectsBeforeLoading { get; }
    protected abstract bool CompileProjectsAfterLoading { get; }

    public virtual Task OnLoadingStartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public virtual Task OnLoadingCompletedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public virtual void OnProjectRestoreStarted(string documentPath, int progress) { }
    public virtual void OnProjectRestoreCompleted(string documentPath, ProcessResult result) { }
    public virtual void OnProjectLoadStarted(string documentPath, int progress) { }
    public virtual void OnProjectLoadCompleted(Project project) { }
    public virtual void OnProjectCompilationStarted(string documentPath, int progress) { }
    public virtual void OnProjectCompilationCompleted(string documentPath) { }
    protected abstract void OnWorkspaceStateChanged(Solution newSolution);

    protected async Task LoadProjectsAsync(MSBuildWorkspace workspace, string[] projectFilePaths, IAnalyzerAssemblyLoader? analyzerLoader, CancellationToken cancellationToken) {
        CurrentSessionLogger.Debug($"Loading projects: {string.Join(';', projectFilePaths)}"); ;
        ProgressHandler.Reset();
        ProgressHandler.ScheduleOperations(projectFilePaths.Length);

        foreach (var path in projectFilePaths) {
            await SafeExtensions.InvokeAsync(async () => {
                if (RestoreProjectsBeforeLoading) {
                    OnProjectRestoreStarted(path, ProgressHandler.GetProgress());
                    var result = await workspace.RestoreProjectAsync(path, WorkspaceProperties, cancellationToken);
                    OnProjectRestoreCompleted(path, result);
                }

                OnProjectLoadStarted(path, ProgressHandler.GetProgress());
                var project = await workspace.OpenProjectAsync(path, null, cancellationToken);
                if (RuntimeInfo.IsWindows && analyzerLoader != null) { // issues/33
                    var solution = project.Solution.WithShadowCopiedAnalyzerReferences(analyzerLoader);
                    project = solution.GetProject(project.Id) ?? project;
                }
                OnWorkspaceStateChanged(project.Solution);

                if (CompileProjectsAfterLoading) {
                    OnProjectCompilationStarted(path, ProgressHandler.GetProgress());
                    _ = await project.GetCompilationAsync(cancellationToken);
                    OnProjectCompilationCompleted(path);
                }

                ProgressHandler.CompleteOperation();
                OnProjectLoadCompleted(project);
            });
        }

        CurrentSessionLogger.Debug($"Projects loading completed, loaded {workspace.CurrentSolution.ProjectIds.Count} projects");
    }
}
