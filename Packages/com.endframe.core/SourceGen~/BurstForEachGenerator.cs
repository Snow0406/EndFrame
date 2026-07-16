// BurstForEachGenerator.cs — IIncrementalGenerator 메인 진입점
// SystemBase 서브클래스에서 BurstForEach 호출을 찾아 Burst 호환 코드를 생성한다.
//
// 전체 흐름:
// 1. partial class + SystemBase 상속 + BurstForEach 호출이 있는 클래스를 찾음
// 2. LambdaAnalyzer로 각 호출의 컴포넌트, 캡처 변수, 본문을 분석
// 3. CodeEmitter로 delegate, FunctionPointer, ExecuteUpdate override를 생성

using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EndFrame.SourceGen
{
    [Generator]
    public class BurstForEachGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // Step 1: BurstForEach 호출이 포함된 클래스 후보를 빠르게 필터링 (구문 수준)
            var classDeclarations = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => IsCandidate(node),
                transform: static (ctx, ct) =>
                {
                    var classDecl = GetContainingClass(ctx.Node);
                    if (classDecl == null) return null;
                    return LambdaAnalyzer.AnalyzeClass(classDecl, ctx.SemanticModel, ct);
                }
            ).Where(static info => info != null);

            // 같은 클래스가 여러 BurstForEach에서 중복 감지될 수 있으므로 클래스명으로 deduplicate
            var distinctClasses = classDeclarations.Collect()
                .SelectMany(static (infos, _) =>
                {
                    return infos
                        .Where(i => i != null)
                        .GroupBy(i => $"{i.Namespace}.{i.ClassName}")
                        .Select(g => g.First())
                        .ToImmutableArray();
                });

            // Step 2: 각 클래스에 대해 코드 생성
            context.RegisterSourceOutput(distinctClasses, static (spc, classInfo) =>
            {
                if (classInfo == null) return;

                var code = CodeEmitter.Emit(classInfo);
                spc.AddSource(
                    $"{classInfo.ClassName}_BurstGenerated.g.cs",
                    code);
            });
        }

        /// <summary>
        /// 구문 수준 빠른 필터: .BurstForEach( 호출을 포함하는 InvocationExpression인지 확인.
        /// </summary>
        private static bool IsCandidate(SyntaxNode node)
        {
            if (node is InvocationExpressionSyntax invocation)
            {
                if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
                {
                    string name = memberAccess.Name.Identifier.Text;
                    return name == "BurstForEach" || name == "BurstForEachParallel";
                }
            }
            return false;
        }

        /// <summary>
        /// 노드를 감싸는 가장 안쪽 클래스 선언을 찾는다.
        /// </summary>
        private static ClassDeclarationSyntax GetContainingClass(SyntaxNode node)
        {
            return node.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
        }
    }
}
