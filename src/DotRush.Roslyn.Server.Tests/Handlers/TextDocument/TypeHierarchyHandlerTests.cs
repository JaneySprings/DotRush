using DotRush.Common.Extensions;
using DotRush.Protocol.Models;
using DotRush.Roslyn.Server.Handlers.TextDocument;
using DotRush.Roslyn.Server.Services;
using DotRush.Roslyn.Server.Tests.Extensions;
using NUnit.Framework;

namespace DotRush.Roslyn.Server.Tests;

public class TypeHierarchyHandlerMock : TypeHierarchyHandler {
    public TypeHierarchyHandlerMock(NavigationService navigationService) : base(navigationService) { }

    public new Task<List<TypeHierarchyItem>?> Handle(TypeHierarchyPrepareParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
    public new Task<List<TypeHierarchyItem>?> Handle(TypeHierarchySupertypesParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
    public new Task<List<TypeHierarchyItem>?> Handle(TypeHierarchySubtypesParams request, CancellationToken token) {
        return base.Handle(request, token);
    }
}

public class TypeHierarchyHandlerTests : MultitargetProjectFixture {
    private TypeHierarchyHandlerMock handler;
    private NavigationService navigationService;

    [SetUp]
    public void SetUp() {
        navigationService = new NavigationService(Workspace);
        handler = new TypeHierarchyHandlerMock(navigationService);
    }

    [Test]
    public async Task PrepareTypeDeclarationTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class MyClass {
}
");

        var result = await PrepareAsync(documentPath, 3, 8);

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Name, Is.EqualTo("MyClass"));
        Assert.That(result[0].Detail, Is.EqualTo("Tests.MyClass"));
        Assert.That(result[0].Kind, Is.EqualTo(SymbolKind.Class));
        Assert.That(PathExtensions.Equals(result[0].Uri.FileSystemPath, documentPath), Is.True);
        Assert.That(result[0].SelectionRange, Is.EqualTo(PositionExtensions.CreateRange(3, 6, 3, 13)));
    }
    [TestCase(6, 13)]
    [TestCase(7, 26)]
    [TestCase(8, 13)]
    public async Task PrepareVariableTest(int line, int character) {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class MyClass {
}
class Usage {
    MyClass? field;
    void Method(MyClass parameter) {
        var local = new MyClass();
    }
}
");

        var result = await PrepareAsync(documentPath, line, character);

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Name, Is.EqualTo("MyClass"));
    }
    [Test]
    public async Task PrepareNamespaceTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class MyClass {
}
");

        var result = await PrepareAsync(documentPath, 1, 12);

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task SupertypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

interface IShape {
}
class Shape {
}
class Square : Shape, IShape, IDisposable {
    public void Dispose() {}
}
");

        var items = await PrepareAsync(documentPath, 7, 8);
        Assert.That(items, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySupertypesParams { Item = items[0] }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(3));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "Shape" && it.Kind == SymbolKind.Class));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "IShape" && it.Kind == SymbolKind.Interface));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Detail == "System.IDisposable"));
    }
    [Test]
    public async Task InterfaceSupertypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

interface IShape {
}
interface ISolid : IShape {
}
");

        var items = await PrepareAsync(documentPath, 5, 12);
        Assert.That(items, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySupertypesParams { Item = items[0] }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Name, Is.EqualTo("IShape"));
    }

    [Test]
    public async Task ClassSubtypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class Shape {
}
class Square : Shape {
}
class BigSquare : Square {
}
");

        var items = await PrepareAsync(documentPath, 3, 8);
        Assert.That(items, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySubtypesParams { Item = items[0] }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Name, Is.EqualTo("Square"));
        Assert.That(result[0].SelectionRange, Is.EqualTo(PositionExtensions.CreateRange(5, 6, 5, 12)));
    }
    [Test]
    public async Task InterfaceSubtypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

interface IShape {
}
interface ISolid : IShape {
}
class Square : IShape {
}
struct Point : IShape {
}
");

        var items = await PrepareAsync(documentPath, 3, 12);
        Assert.That(items, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySubtypesParams { Item = items[0] }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(3));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "ISolid" && it.Kind == SymbolKind.Interface));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "Square" && it.Kind == SymbolKind.Class));
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "Point" && it.Kind == SymbolKind.Struct));
    }
    [Test]
    public async Task NestedSubtypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class Shape {
}
class Square : Shape {
}
class BigSquare : Square {
}
");

        var items = await PrepareAsync(documentPath, 3, 8);
        Assert.That(items, Has.Count.EqualTo(1));

        var subtypes = await handler.Handle(new TypeHierarchySubtypesParams { Item = items[0] }, CancellationToken.None);
        Assert.That(subtypes, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySubtypesParams { Item = subtypes[0] }, CancellationToken.None);

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Name, Is.EqualTo("BigSquare"));
    }
    [Test]
    public async Task DecompiledTypeSubtypesTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class MyClass : IDisposable {
    public void Dispose() {}
}
");

        var items = await PrepareAsync(documentPath, 3, 20);
        Assert.That(items, Has.Count.EqualTo(1));

        var result = await handler.Handle(new TypeHierarchySubtypesParams { Item = items[0] }, CancellationToken.None);
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "MyClass"));

        var definitions = await new DefinitionHandlerMock(navigationService).Handle(new DefinitionParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(3, 20)
        }, CancellationToken.None);
        Assert.That(definitions, Is.Not.Empty);

        items = await PrepareAsync(documentPath, 3, 20);
        Assert.That(items, Has.Count.EqualTo(1));

        result = await handler.Handle(new TypeHierarchySubtypesParams { Item = items[0] }, CancellationToken.None);
        Assert.That(result, Has.One.Matches<TypeHierarchyItem>(it => it?.Name == "MyClass"));
    }
    [Test]
    public async Task UnknownItemTest() {
        var documentPath = CreateDocument(nameof(TypeHierarchyHandlerTests), @"
namespace Tests;

class MyClass {
}
");
        var item = new TypeHierarchyItem { Name = "MyClass", Uri = documentPath.CreateDocumentId().Uri, Data = 1 };

        var supertypes = await handler.Handle(new TypeHierarchySupertypesParams { Item = item }, CancellationToken.None);
        var subtypes = await handler.Handle(new TypeHierarchySubtypesParams { Item = item }, CancellationToken.None);

        Assert.That(supertypes, Is.Null);
        Assert.That(subtypes, Is.Null);
    }

    private Task<List<TypeHierarchyItem>?> PrepareAsync(string documentPath, int line, int character) {
        return handler.Handle(new TypeHierarchyPrepareParams() {
            TextDocument = documentPath.CreateDocumentId(),
            Position = PositionExtensions.CreatePosition(line, character)
        }, CancellationToken.None);
    }
}
