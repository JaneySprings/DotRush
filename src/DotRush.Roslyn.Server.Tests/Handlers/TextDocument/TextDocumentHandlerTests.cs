using DotRush.Protocol.Models;
using DotRush.Roslyn.Server.Handlers.TextDocument;
using DotRush.Roslyn.Server.Services;
using DotRush.Roslyn.Server.Tests.Extensions;
using DotRush.Roslyn.Workspaces.Extensions;
using NUnit.Framework;

namespace DotRush.Roslyn.Server.Tests;

public class TextDocumentHandlerMock : TextDocumentHandler {
    public TextDocumentHandlerMock(WorkspaceService workspaceService, CodeAnalysisService codeAnalysisService) : base(workspaceService, codeAnalysisService) { }

    public new Task Handle(DidOpenTextDocumentParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
    public new Task Handle(DidChangeTextDocumentParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
    public new Task Handle(DidCloseTextDocumentParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
}

public class TextDocumentHandlerTests : MultitargetProjectFixture {
    private TextDocumentHandlerMock handler;

    [SetUp]
    public void SetUp() {
        handler = new TextDocumentHandlerMock(Workspace, new CodeAnalysisService(new ConfigurationService(null), null));
    }

    [Test]
    public async Task OpenDocumentWithUnsavedTextTest() {
        var documentPath = CreateDocument(nameof(OpenDocumentWithUnsavedTextTest), "class Saved { }");

        await handler.Handle(new DidOpenTextDocumentParams {
            TextDocument = new TextDocumentItem { Uri = documentPath.CreateDocumentId().Uri, Text = "class Unsaved { }" }
        }, CancellationToken.None);

        Assert.That(await GetDocumentTextAsync(documentPath), Is.EqualTo("class Unsaved { }"));
    }
    [Test]
    public async Task CloseDocumentWithUnsavedTextTest() {
        var documentPath = CreateDocument(nameof(CloseDocumentWithUnsavedTextTest), "class Saved { }");

        await handler.Handle(new DidChangeTextDocumentParams {
            TextDocument = new VersionedTextDocumentIdentifier(documentPath.CreateDocumentId().Uri, 2),
            ContentChanges = new List<TextDocumentContentChangeEvent> { new TextDocumentContentChangeEvent { Text = "class Unsaved { }" } }
        }, CancellationToken.None);
        Assert.That(await GetDocumentTextAsync(documentPath), Is.EqualTo("class Unsaved { }"));

        await handler.Handle(new DidCloseTextDocumentParams { TextDocument = documentPath.CreateDocumentId() }, CancellationToken.None);
        Assert.That(await GetDocumentTextAsync(documentPath), Is.EqualTo("class Saved { }"));
    }

    private async Task<string> GetDocumentTextAsync(string documentPath) {
        var solution = Workspace.Solution!;
        var document = solution.GetDocument(solution.GetDocumentIdsWithFilePathV2(documentPath).First())!;
        var sourceText = await document.GetTextAsync();
        return sourceText.ToString();
    }
}
