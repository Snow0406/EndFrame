// QueryGenerator.cs — [Query] 필드의 OnCreate 초기화 코드를 생성

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EndFrame.SourceGen
{
    [Generator]
    public sealed class QueryGenerator : IIncrementalGenerator
    {
        private const string QueryAttributeName = "EndFrame.Core.ECS.QueryAttribute";
        private const string QueryBuilderName = "EndFrame.Core.ECS.QueryBuilder";
        private const string SystemBaseName = "EndFrame.Core.ECS.SystemBase";
        private const string WorldName = "EndFrame.Core.ECS.World";

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var queryFields = context.SyntaxProvider.CreateSyntaxProvider(
                    predicate: static (node, _) => IsCandidate(node),
                    transform: static (ctx, ct) => AnalyzeField(ctx, ct))
                .Where(static result => result != null);

            context.RegisterSourceOutput(queryFields.Collect(), static (spc, results) =>
            {
                EmitResults(spc, results);
            });
        }

        private static bool IsCandidate(SyntaxNode node)
        {
            return node is VariableDeclaratorSyntax variable &&
                   variable.Parent?.Parent is FieldDeclarationSyntax field &&
                   field.AttributeLists.Count > 0;
        }

        private static QueryFieldAnalysis AnalyzeField(
            GeneratorSyntaxContext context,
            CancellationToken cancellationToken)
        {
            var variable = (VariableDeclaratorSyntax)context.Node;
            var field = context.SemanticModel.GetDeclaredSymbol(variable, cancellationToken)
                as IFieldSymbol;
            if (field == null)
                return null;

            var queryAttribute = field.GetAttributes().FirstOrDefault(attribute =>
                attribute.AttributeClass?.ToDisplayString() == QueryAttributeName);
            if (queryAttribute == null)
                return null;

            var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            var location = variable.Identifier.GetLocation();
            var systemType = field.ContainingType;

            if (!DerivesFrom(systemType, SystemBaseName))
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.QueryRequiresSystemBase,
                    location,
                    systemType.Name));
            }

            if (field.IsStatic || field.IsReadOnly ||
                field.Type.ToDisplayString() != QueryBuilderName)
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.InvalidQueryField,
                    location,
                    field.Name));
            }

            var containingTypes = GetContainingTypes(systemType);
            if (containingTypes.Any(type =>
                    type.TypeKind != TypeKind.Class || !IsPartial(type, cancellationToken)))
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.QueryMissingPartial,
                    location,
                    systemType.Name));
            }

            if (HasDeclaredOnCreate(systemType) || HasInheritedOnCreateOverride(systemType))
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.QueryOnCreateConflict,
                    location,
                    systemType.Name));
            }

            var withTypes = new List<ITypeSymbol>();
            var withoutTypes = new List<ITypeSymbol>();
            ExtractComponentTypes(queryAttribute, withTypes, withoutTypes);

            foreach (var type in withTypes.Concat(withoutTypes))
            {
                if (type.TypeKind == TypeKind.Error || !type.IsUnmanagedType)
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.InvalidQueryComponent,
                        location,
                        type.ToDisplayString()));
                }
            }

            QueryFieldInfo info = null;
            if (diagnostics.Count == 0)
            {
                info = new QueryFieldInfo
                {
                    TypeKey = systemType.ToDisplayString(
                        SymbolDisplayFormat.FullyQualifiedFormat),
                    Namespace = systemType.ContainingNamespace.IsGlobalNamespace
                        ? ""
                        : systemType.ContainingNamespace.ToDisplayString(),
                    ContainingTypes = containingTypes
                        .Select(CreateTypeDeclarationName)
                        .ToImmutableArray(),
                    FieldName = EscapeIdentifier(field.Name),
                    WithTypes = withTypes
                        .Select(ToFullyQualifiedName)
                        .ToImmutableArray(),
                    WithoutTypes = withoutTypes
                        .Select(ToFullyQualifiedName)
                        .ToImmutableArray(),
                    FilePath = variable.SyntaxTree.FilePath ?? "",
                    SpanStart = variable.SpanStart
                };
            }

            return new QueryFieldAnalysis(info, diagnostics.ToImmutable());
        }

        private static void EmitResults(
            SourceProductionContext context,
            ImmutableArray<QueryFieldAnalysis> results)
        {
            foreach (var result in results)
            {
                foreach (var diagnostic in result.Diagnostics)
                    context.ReportDiagnostic(diagnostic);
            }

            var groups = results
                .Where(result => result.Info != null)
                .Select(result => result.Info)
                .GroupBy(info => info.TypeKey, StringComparer.Ordinal);

            foreach (var group in groups)
            {
                var fields = group
                    .OrderBy(info => info.FilePath, StringComparer.Ordinal)
                    .ThenBy(info => info.SpanStart)
                    .ToArray();

                var source = EmitSystem(fields);
                context.AddSource(
                    $"{SanitizeHintName(group.Key)}_QueriesGenerated.g.cs",
                    source);
            }
        }

        private static string EmitSystem(QueryFieldInfo[] fields)
        {
            var first = fields[0];
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("// EndFrame Query Source Generator에 의해 자동 생성됨");
            sb.AppendLine("// 이 파일을 수동으로 수정하지 마세요.");
            sb.AppendLine();

            string indent = "";
            if (!string.IsNullOrEmpty(first.Namespace))
            {
                sb.AppendLine($"namespace {first.Namespace}");
                sb.AppendLine("{");
                indent = "    ";
            }

            foreach (var typeName in first.ContainingTypes)
            {
                sb.AppendLine($"{indent}partial class {typeName}");
                sb.AppendLine($"{indent}{{");
                indent += "    ";
            }

            sb.AppendLine(
                $"{indent}public override void OnCreate(global::EndFrame.Core.ECS.World world)");
            sb.AppendLine($"{indent}{{");

            foreach (var field in fields)
            {
                sb.Append($"{indent}    {field.FieldName} = world.CreateQuery()");
                foreach (var type in field.WithTypes)
                {
                    sb.AppendLine();
                    sb.Append($"{indent}        .With<{type}>()");
                }
                foreach (var type in field.WithoutTypes)
                {
                    sb.AppendLine();
                    sb.Append($"{indent}        .Without<{type}>()");
                }
                sb.AppendLine(";");
            }

            sb.AppendLine($"{indent}}}");

            for (int i = first.ContainingTypes.Length - 1; i >= 0; i--)
            {
                indent = indent.Substring(0, indent.Length - 4);
                sb.AppendLine($"{indent}}}");
            }

            if (!string.IsNullOrEmpty(first.Namespace))
                sb.AppendLine("}");

            return sb.ToString();
        }

        private static void ExtractComponentTypes(
            AttributeData attribute,
            List<ITypeSymbol> withTypes,
            List<ITypeSymbol> withoutTypes)
        {
            if (attribute.ConstructorArguments.Length > 0)
                AddType(attribute.ConstructorArguments[0], withTypes);

            if (attribute.ConstructorArguments.Length > 1)
                AddTypes(attribute.ConstructorArguments[1], withTypes);

            foreach (var argument in attribute.NamedArguments)
            {
                if (argument.Key == "Without")
                    AddTypes(argument.Value, withoutTypes);
            }
        }

        private static void AddTypes(TypedConstant constant, List<ITypeSymbol> target)
        {
            if (constant.Kind == TypedConstantKind.Array)
            {
                foreach (var item in constant.Values)
                    AddType(item, target);
            }
            else
            {
                AddType(constant, target);
            }
        }

        private static void AddType(TypedConstant constant, List<ITypeSymbol> target)
        {
            if (constant.Kind == TypedConstantKind.Type && constant.Value is ITypeSymbol type)
                target.Add(type);
        }

        private static bool HasDeclaredOnCreate(INamedTypeSymbol type)
        {
            return type.GetMembers("OnCreate")
                .OfType<IMethodSymbol>()
                .Any(IsOnCreateMethod);
        }

        private static bool HasInheritedOnCreateOverride(INamedTypeSymbol type)
        {
            var current = type.BaseType;
            while (current != null)
            {
                var onCreate = current.GetMembers("OnCreate")
                    .OfType<IMethodSymbol>()
                    .FirstOrDefault(IsOnCreateMethod);
                if (onCreate != null)
                    return current.ToDisplayString() != SystemBaseName;

                current = current.BaseType;
            }

            return false;
        }

        private static bool IsOnCreateMethod(IMethodSymbol method)
        {
            return !method.IsStatic &&
                   method.Parameters.Length == 1 &&
                   method.Parameters[0].Type.ToDisplayString() == WorldName;
        }

        private static bool DerivesFrom(INamedTypeSymbol type, string baseTypeName)
        {
            var current = type.BaseType;
            while (current != null)
            {
                if (current.ToDisplayString() == baseTypeName)
                    return true;
                current = current.BaseType;
            }

            return false;
        }

        private static ImmutableArray<INamedTypeSymbol> GetContainingTypes(INamedTypeSymbol type)
        {
            var types = new List<INamedTypeSymbol>();
            var current = type;
            while (current != null)
            {
                types.Insert(0, current);
                current = current.ContainingType;
            }

            return types.ToImmutableArray();
        }

        private static bool IsPartial(
            INamedTypeSymbol type,
            CancellationToken cancellationToken)
        {
            bool foundDeclaration = false;
            foreach (var syntaxReference in type.DeclaringSyntaxReferences)
            {
                if (!(syntaxReference.GetSyntax(cancellationToken) is TypeDeclarationSyntax declaration))
                    continue;

                foundDeclaration = true;
                if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
                    return false;
            }

            return foundDeclaration;
        }

        private static string CreateTypeDeclarationName(INamedTypeSymbol type)
        {
            var name = EscapeIdentifier(type.Name);
            if (type.TypeParameters.Length == 0)
                return name;

            return $"{name}<{string.Join(", ", type.TypeParameters.Select(parameter =>
                EscapeIdentifier(parameter.Name)))}>";
        }

        private static string ToFullyQualifiedName(ITypeSymbol type)
        {
            return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        }

        private static string EscapeIdentifier(string name)
        {
            return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None
                ? "@" + name
                : name;
        }

        private static string SanitizeHintName(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        private sealed class QueryFieldAnalysis
        {
            public QueryFieldInfo Info { get; }
            public ImmutableArray<Diagnostic> Diagnostics { get; }

            public QueryFieldAnalysis(
                QueryFieldInfo info,
                ImmutableArray<Diagnostic> diagnostics)
            {
                Info = info;
                Diagnostics = diagnostics;
            }
        }

        private sealed class QueryFieldInfo
        {
            public string TypeKey { get; set; }
            public string Namespace { get; set; }
            public ImmutableArray<string> ContainingTypes { get; set; }
            public string FieldName { get; set; }
            public ImmutableArray<string> WithTypes { get; set; }
            public ImmutableArray<string> WithoutTypes { get; set; }
            public string FilePath { get; set; }
            public int SpanStart { get; set; }
        }
    }
}
