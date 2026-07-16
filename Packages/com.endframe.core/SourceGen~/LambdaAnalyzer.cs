// LambdaAnalyzer.cs — Roslyn 구문/시맨틱 분석으로 BurstForEach 호출 정보 추출
// BurstForEach 호출에서 컴포넌트 타입, 캡처 변수, 람다 본문, 쿼리 체인을 분석

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EndFrame.SourceGen
{
    public static class LambdaAnalyzer
    {
        /// <summary>
        /// SystemBase 서브클래스에서 모든 BurstForEach 호출을 분석한다.
        /// 반환: SystemClassInfo (null이면 분석 실패 또는 BurstForEach 없음)
        /// </summary>
        public static SystemClassInfo AnalyzeClass(
            ClassDeclarationSyntax classDecl,
            SemanticModel semanticModel,
            CancellationToken ct)
        {
            // partial 확인
            if (!classDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
                return null;

            // SystemBase 상속 확인 (시맨틱)
            var classSymbol = semanticModel.GetDeclaredSymbol(classDecl, ct);
            var systemBaseSymbol = classSymbol == null ? null : FindSystemBase(classSymbol);
            if (classSymbol == null || systemBaseSymbol == null)
                return null;

            // OnUpdate 메서드 찾기
            var onUpdateMethod = classDecl.Members
                .OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(m => m.Identifier.Text == "OnUpdate"
                    && m.Modifiers.Any(SyntaxKind.OverrideKeyword));
            if (onUpdateMethod?.Body == null)
                return null;

            // BurstForEach 호출 수집
            var burstCalls = new List<BurstForEachInfo>();
            var invocations = onUpdateMethod.Body.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Where(inv => IsBurstForEachInvocation(inv));

            foreach (var inv in invocations)
            {
                ct.ThrowIfCancellationRequested();
                var info = AnalyzeSingleCall(inv, semanticModel, classSymbol, ct);
                if (info != null)
                    burstCalls.Add(info);
            }

            if (burstCalls.Count == 0)
                return null;

            // OnUpdate의 각 statement 분석
            var statements = new List<StatementInfo>();
            foreach (var stmt in onUpdateMethod.Body.Statements)
            {
                var lineSpan = stmt.GetLocation().GetLineSpan();
                var burstCall = burstCalls.FirstOrDefault(b =>
                    stmt.ToFullString().Contains($".{b.MethodName}(") &&
                    b.StartLine == lineSpan.StartLinePosition.Line);

                statements.Add(new StatementInfo
                {
                    Text = stmt.ToFullString().TrimEnd(),
                    BurstCall = burstCall,
                    StartLine = lineSpan.StartLinePosition.Line
                });
            }

            // containing type 계층
            var containingTypes = new List<string>();
            var current = classDecl;
            while (current != null)
            {
                containingTypes.Insert(0, current.Identifier.Text);
                current = current.Parent as ClassDeclarationSyntax;
            }

            var usingDirectives = classDecl.SyntaxTree.GetCompilationUnitRoot(ct).Usings
                .Concat(classDecl.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Reverse()
                    .SelectMany(ns => ns.Usings))
                .Select(u => u.WithoutTrivia().ToFullString())
                .Distinct()
                .ToList();

            return new SystemClassInfo
            {
                Namespace = classSymbol.ContainingNamespace?.IsGlobalNamespace == true
                    ? "" : classSymbol.ContainingNamespace?.ToDisplayString() ?? "",
                ClassName = classSymbol.Name,
                CanAccessSystemBaseInternals =
                    SymbolEqualityComparer.Default.Equals(
                        systemBaseSymbol.ContainingAssembly,
                        classSymbol.ContainingAssembly) ||
                    systemBaseSymbol.ContainingAssembly.GivesAccessTo(classSymbol.ContainingAssembly),
                UsingDirectives = usingDirectives,
                ContainingTypes = containingTypes,
                BurstCalls = burstCalls,
                OnUpdateStatements = statements
            };
        }

        /// <summary>
        /// 단일 BurstForEach 호출을 분석한다.
        /// </summary>
        private static BurstForEachInfo AnalyzeSingleCall(
            InvocationExpressionSyntax invocation,
            SemanticModel semanticModel,
            INamedTypeSymbol classSymbol,
            CancellationToken ct)
        {
            // 인자가 람다인지 확인
            var args = invocation.ArgumentList.Arguments;
            if (args.Count < 1) return null;

            var lambdaExpr = args[0].Expression as ParenthesizedLambdaExpressionSyntax;
            if (lambdaExpr == null) return null;

            // 줄 번호로 고유 ID 생성
            var lineSpan = invocation.GetLocation().GetLineSpan();
            int startLine = lineSpan.StartLinePosition.Line;
            string uniqueId = $"L{startLine + 1}";

            // 컴포넌트 파라미터 추출
            var components = new List<ComponentParam>();
            bool hasEntity = false;

            foreach (var param in lambdaExpr.ParameterList.Parameters)
            {
                ct.ThrowIfCancellationRequested();
                if (param.Type == null) continue;

                var typeInfo = semanticModel.GetTypeInfo(param.Type, ct);
                var paramType = typeInfo.Type;
                if (paramType == null) continue;

                // 첫 파라미터가 Entity인지 확인
                if (components.Count == 0 && !hasEntity && paramType.Name == "Entity"
                    && IsInNamespace(paramType, "EndFrame.Core.ECS"))
                {
                    hasEntity = true;
                    continue;
                }

                bool isRef = param.Modifiers.Any(SyntaxKind.RefKeyword);
                bool isIn = param.Modifiers.Any(SyntaxKind.InKeyword);

                components.Add(new ComponentParam
                {
                    TypeName = paramType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    FullTypeName = paramType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    ParamName = param.Identifier.Text,
                    IsReadOnly = isIn && !isRef
                });
            }

            // 캡처 변수 추출
            var capturedVars = ExtractCapturedVariables(lambdaExpr, semanticModel, ct);

            // 람다 본문 추출
            string bodyText = ExtractLambdaBody(lambdaExpr);

            // 쿼리 표현식 추출 (BurstForEach의 receiver)
            string queryExpr = ExtractQueryExpression(invocation);
            bool isParallel = invocation.Expression is MemberAccessExpressionSyntax methodAccess
                && methodAccess.Name.Identifier.Text == "BurstForEachParallel";

            // 원본 statement 추출
            var parentStatement = invocation.Ancestors()
                .OfType<ExpressionStatementSyntax>().FirstOrDefault();
            string originalStatement = parentStatement?.ToFullString().TrimEnd() ?? invocation.ToFullString();

            // containing type 계층
            var classDecl = invocation.Ancestors()
                .OfType<ClassDeclarationSyntax>().FirstOrDefault();
            var containingTypes = new List<string>();
            var current = classDecl;
            while (current != null)
            {
                containingTypes.Insert(0, current.Identifier.Text);
                current = current.Parent as ClassDeclarationSyntax;
            }

            return new BurstForEachInfo
            {
                Namespace = classSymbol.ContainingNamespace?.IsGlobalNamespace == true
                    ? "" : classSymbol.ContainingNamespace?.ToDisplayString() ?? "",
                ClassName = classSymbol.Name,
                UniqueId = uniqueId,
                Components = components,
                CapturedVars = capturedVars,
                LambdaBodyText = bodyText,
                HasEntity = hasEntity,
                QueryExpression = queryExpr,
                IsParallel = isParallel,
                ContainingTypes = containingTypes,
                OriginalStatementText = originalStatement,
                StartLine = startLine
            };
        }

        /// <summary>
        /// 람다에서 캡처된 외부 변수를 추출한다.
        /// DataFlowAnalysis.DataFlowsIn에서 로컬 변수/파라미터만 필터링.
        /// </summary>
        private static List<CapturedVar> ExtractCapturedVariables(
            ParenthesizedLambdaExpressionSyntax lambda,
            SemanticModel semanticModel,
            CancellationToken ct)
        {
            var result = new List<CapturedVar>();
            var body = lambda.Body;
            if (body == null) return result;

            DataFlowAnalysis dataFlow;
            if (body is BlockSyntax block && block.Statements.Count > 0)
            {
                dataFlow = semanticModel.AnalyzeDataFlow(block.Statements.First(), block.Statements.Last());
            }
            else if (body is ExpressionSyntax expr)
            {
                dataFlow = semanticModel.AnalyzeDataFlow(expr);
            }
            else
            {
                return result;
            }

            if (dataFlow == null || !dataFlow.Succeeded)
                return result;

            // DataFlowsIn: 외부에서 정의되어 람다 내부에서 읽히는 변수
            foreach (var symbol in dataFlow.DataFlowsIn)
            {
                ct.ThrowIfCancellationRequested();

                ITypeSymbol typeSymbol = null;
                string name = symbol.Name;

                if (symbol is ILocalSymbol local)
                    typeSymbol = local.Type;
                else if (symbol is IParameterSymbol param)
                {
                    // OnUpdate의 'world' 파라미터는 managed → 캡처 불가
                    // 하지만 값을 직접 사용하진 않으므로 보통 필터됨
                    typeSymbol = param.Type;
                }
                else
                {
                    // 필드, 프로퍼티 등 → this 캡처 → Burst 불가
                    continue;
                }

                if (typeSymbol == null) continue;

                // 람다 자체의 파라미터는 제외 (DataFlowsIn에 포함되지 않지만 안전장치)
                bool isLambdaParam = lambda.ParameterList.Parameters
                    .Any(p => p.Identifier.Text == name);
                if (isLambdaParam) continue;

                result.Add(new CapturedVar
                {
                    Name = name,
                    TypeName = typeSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    FullTypeName = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                });
            }

            return result;
        }

        /// <summary>
        /// 람다 본문 텍스트를 추출한다 (중괄호 제외, statements만).
        /// </summary>
        private static string ExtractLambdaBody(ParenthesizedLambdaExpressionSyntax lambda)
        {
            if (lambda.Body is BlockSyntax block)
            {
                // 각 statement를 추출하되, 선행 공백을 정리
                var lines = new List<string>();
                foreach (var stmt in block.Statements)
                {
                    lines.Add(stmt.ToFullString().Trim());
                }
                return string.Join("\n                ", lines);
            }
            else
            {
                // 표현식 본문
                return lambda.Body.ToFullString().Trim() + ";";
            }
        }

        /// <summary>
        /// BurstForEach의 receiver(쿼리 빌더 체인)를 추출한다.
        /// e.g., "world.CreateQuery().With&lt;Position&gt;().With&lt;Velocity&gt;()" 부분을 반환.
        /// </summary>
        private static string ExtractQueryExpression(InvocationExpressionSyntax invocation)
        {
            // invocation: receiver.BurstForEach(lambda)
            // receiver = world.CreateQuery().With<T>()...
            if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
            {
                return memberAccess.Expression.ToFullString().Trim();
            }
            return "query";
        }

        /// <summary>
        /// InvocationExpression이 .BurstForEach( 호출인지 판단 (구문 수준).
        /// </summary>
        public static bool IsBurstForEachInvocation(InvocationExpressionSyntax inv)
        {
            if (inv.Expression is MemberAccessExpressionSyntax memberAccess)
            {
                string name = memberAccess.Name.Identifier.Text;
                return name == "BurstForEach" || name == "BurstForEachParallel";
            }
            return false;
        }

        /// <summary>
        /// 타입이 특정 네임스페이스에 속하는지 확인.
        /// </summary>
        private static bool IsInNamespace(ITypeSymbol type, string ns)
        {
            return type.ContainingNamespace?.ToDisplayString() == ns;
        }

        /// <summary>
        /// 클래스가 SystemBase를 상속하는지 재귀적으로 확인.
        /// </summary>
        private static INamedTypeSymbol FindSystemBase(INamedTypeSymbol classSymbol)
        {
            var current = classSymbol.BaseType;
            while (current != null)
            {
                if (current.Name == "SystemBase"
                    && current.ContainingNamespace?.ToDisplayString() == "EndFrame.Core.ECS")
                    return current;
                current = current.BaseType;
            }
            return null;
        }
    }
}
