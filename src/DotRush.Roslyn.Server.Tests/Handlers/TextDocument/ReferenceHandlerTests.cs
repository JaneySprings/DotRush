using DotRush.Common.Extensions;
using DotRush.Protocol.Models;
using DotRush.Roslyn.Server.Handlers.TextDocument;
using DotRush.Roslyn.Server.Services;
using DotRush.Roslyn.Server.Tests.Extensions;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace DotRush.Roslyn.Server.Tests;

public class ReferencesHandlerMock : ReferenceHandler {
    public ReferencesHandlerMock(NavigationService navigationService) : base(navigationService) { }

    public new Task<List<Location>?> Handle(ReferenceParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
}

public class ReferenceHandlerTests : MultitargetProjectFixture {
    private ReferencesHandlerMock handler;
    private NavigationService navigationService;

    [SetUp]
    public void SetUp() {
        navigationService = new NavigationService(Workspace);
        handler = new ReferencesHandlerMock(navigationService);
    }

    [Test]
    public async Task GeneralHandlerTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass1 {
    public static int MyProp { get; set; }
}
class MyClass2 {
    void Method() {
        MyClass1.MyProp = 1;
        Console.WriteLine(MyClass1.MyProp);
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 24)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(2));
        Assert.That(PathExtensions.Equals(result[0].Uri.FileSystemPath, documentPath), Is.True);
        Assert.That(PathExtensions.Equals(result[1].Uri.FileSystemPath, documentPath), Is.True);
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(8, 17, 8, 23)));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(9, 35, 9, 41)));
    }

    [Test]
    public async Task IncludeDeclarationTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    public event EventHandler? Changed;
    void Raise() {
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 34),
            Context = new ReferenceContext { IncludeDeclaration = true }
        }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(2));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(4, 31, 4, 38)));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(6, 8, 6, 15)));

        result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 34),
            Context = new ReferenceContext { IncludeDeclaration = false }
        }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DecompiledSymbolReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    void Method() {
        Console.WriteLine();
    }
}
");
        var request = new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(5, 18)
        };

        var result = await handler.Handle(request, CancellationToken.None);
        Assert.That(result, Has.Count.EqualTo(1));

        var definitions = await new DefinitionHandlerMock(navigationService).Handle(new DefinitionParams() {
            TextDocument = request.TextDocument,
            Position = request.Position
        }, CancellationToken.None);
        Assert.That(definitions, Is.Not.Empty);

        result = await handler.Handle(request, CancellationToken.None);
        Assert.That(result, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task PropertyGetReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass1 {
    int MyProp { get; set; }
    void Method() {
        MyProp = 1;
        Console.WriteLine(MyProp);
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 19)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(PathExtensions.Equals(result[0].Uri.FileSystemPath, documentPath), Is.True);
        Assert.That(result[0].Range, Is.EqualTo(PositionExtensions.CreateRange(7, 26, 7, 32)));
    }
    [Test]
    public async Task PropertySetReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass1 {
    int MyProp { get; set; }
    void Method() {
        MyProp = 1;
        Console.WriteLine(MyProp);
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 24)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(PathExtensions.Equals(result[0].Uri.FileSystemPath, documentPath), Is.True);
        Assert.That(result[0].Range, Is.EqualTo(PositionExtensions.CreateRange(6, 8, 6, 14)));
    }

    [Test]
    public async Task ClassReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
}

class Usage {
    MyClass f;
    void M(MyClass p) {
        var l = new MyClass();
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(3, 9)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(3));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(7, 4, 7, 11)));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(8, 11, 8, 18)));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(9, 20, 9, 27)));
    }
    [Test]
    public async Task MethodReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    public void Method() {}
}

class Usage {
    void M() {
        new MyClass().Method();
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 18)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Range, Is.EqualTo(PositionExtensions.CreateRange(9, 22, 9, 28)));
    }
    [Test]
    public async Task FieldReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    public int Field;
}

class Usage {
    void M() {
        new MyClass().Field = 1;
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 18)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Range, Is.EqualTo(PositionExtensions.CreateRange(9, 22, 9, 27)));
    }
    [Test]
    public async Task ConstructorReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    public MyClass() {}
}

class Usage {
    MyClass f;
    void M(MyClass p) {
        var l = new MyClass();
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 12)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Range, Is.EqualTo(PositionExtensions.CreateRange(10, 20, 10, 27)));
    }
    [Test]
    public async Task DirectiveReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

class MyClass {
    public static void Method() {}
}

class Usage {
    void M() {
#if NET10_0
        MyClass.Method();
#else
        MyClass.Method();
#endif
    }
}
");

        var result = await handler.Handle(new ReferenceParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(4, 24)
        }, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Has.Count.EqualTo(2));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(10, 16, 10, 22)));
        Assert.That(result, Has.One.Matches<Location>(it => it.Range == PositionExtensions.CreateRange(12, 16, 12, 22)));
    }

    [Test]
    public async Task CodeGenerationReferenceTest() {
        var documentPath = CreateDocument(nameof(ReferenceHandlerTests), @"
namespace Tests;

public partial class MyClass {
    public static void MyMethod() {}
}
");

        var generatedContent = @"
namespace Tests;

public partial class MyClass {
    public static void GeneratedMethod() {
        MyMethod();
    }
}
";
        var originalSolution = Workspace.Solution!;
        var solution = Workspace.Solution!;
        foreach (var project in solution.Projects) {
            var generatedDoc = project.AddDocument(
                "MyClass.g.cs",
                SourceText.From(generatedContent),
                filePath: Path.Combine("codegen", "MyClass.g.cs"));
            solution = generatedDoc.Project.Solution;
        }

        (Workspace as TestWorkspaceService)?.UpdateSolution(solution);
        try {
            var result = await handler.Handle(new ReferenceParams() {
                TextDocument = documentPath.CreateDocumentId(),
                Position = PositionExtensions.CreatePosition(4, 24)
            }, CancellationToken.None);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Not.Empty);
            Assert.That(result, Has.Some.Matches<Location>(it => !PathExtensions.Equals(it.Uri.FileSystemPath, documentPath)));
        }
        finally {
            (Workspace as TestWorkspaceService)?.UpdateSolution(originalSolution);
        }
    }
}
