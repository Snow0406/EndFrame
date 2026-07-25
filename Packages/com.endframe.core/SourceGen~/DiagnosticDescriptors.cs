// DiagnosticDescriptors.cs — Source Generator 진단 메시지 정의

using Microsoft.CodeAnalysis;

namespace EndFrame.SourceGen
{
    public static class Diagnostics
    {
        private const string Category = "EndFrame.Burst";
        private const string QueryCategory = "EndFrame.Query";

        /// <summary>ENDFRAME001: BurstForEach 내에서 managed 타입 사용 불가.</summary>
        public static readonly DiagnosticDescriptor ManagedTypeInBurst = new DiagnosticDescriptor(
            "ENDFRAME001",
            "BurstForEach 내에서 managed 타입 사용 불가",
            "'{0}'은(는) managed 타입이므로 BurstForEach에서 사용할 수 없습니다",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME002: 캡처 변수는 unmanaged 타입이어야 한다.</summary>
        public static readonly DiagnosticDescriptor NonUnmanagedCapture = new DiagnosticDescriptor(
            "ENDFRAME002",
            "캡처 변수는 unmanaged 타입이어야 합니다",
            "'{0}'은(는) unmanaged가 아니므로 BurstForEach에서 캡처할 수 없습니다",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME003: partial 키워드 누락.</summary>
        public static readonly DiagnosticDescriptor MissingPartial = new DiagnosticDescriptor(
            "ENDFRAME003",
            "BurstForEach를 사용하려면 클래스에 partial이 필요합니다",
            "'{0}' 클래스에 partial 키워드를 추가하세요",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME004: BurstForEach 인자가 람다 표현식이 아님.</summary>
        public static readonly DiagnosticDescriptor NotALambda = new DiagnosticDescriptor(
            "ENDFRAME004",
            "BurstForEach 인자는 람다 표현식이어야 합니다",
            "BurstForEach에는 인라인 람다를 전달해야 합니다 (변수나 메서드 그룹 불가)",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME005: OnUpdate 메서드를 찾을 수 없음.</summary>
        public static readonly DiagnosticDescriptor NoOnUpdateMethod = new DiagnosticDescriptor(
            "ENDFRAME005",
            "BurstForEach를 사용하려면 OnUpdate 메서드 내에서 호출해야 합니다",
            "BurstForEach는 SystemBase.OnUpdate(World) 내에서만 지원됩니다",
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME006: Query 자동 초기화를 위한 partial 키워드 누락.</summary>
        public static readonly DiagnosticDescriptor QueryMissingPartial = new DiagnosticDescriptor(
            "ENDFRAME006",
            "Query 자동 초기화에는 partial 클래스가 필요합니다",
            "'{0}' 및 이를 감싸는 클래스에 partial 키워드를 추가하세요",
            QueryCategory, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME007: QueryAttribute가 잘못된 필드에 지정됨.</summary>
        public static readonly DiagnosticDescriptor InvalidQueryField = new DiagnosticDescriptor(
            "ENDFRAME007",
            "Query는 쓰기 가능한 QueryBuilder 인스턴스 필드에만 사용할 수 있습니다",
            "'{0}' 필드는 private QueryBuilder 같은 쓰기 가능한 인스턴스 필드여야 합니다",
            QueryCategory, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME008: 사용자가 선언한 OnCreate와 자동 생성이 충돌함.</summary>
        public static readonly DiagnosticDescriptor QueryOnCreateConflict = new DiagnosticDescriptor(
            "ENDFRAME008",
            "Query 자동 초기화와 OnCreate를 함께 사용할 수 없습니다",
            "'{0}'에 OnCreate 로직이 이미 있습니다. 자동 Query 초기화 시스템에서는 OnCreate를 제거하세요.",
            QueryCategory, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME009: Query 필드가 SystemBase 밖에 선언됨.</summary>
        public static readonly DiagnosticDescriptor QueryRequiresSystemBase = new DiagnosticDescriptor(
            "ENDFRAME009",
            "Query 자동 초기화는 SystemBase에서만 사용할 수 있습니다",
            "'{0}'은(는) SystemBase를 상속해야 합니다",
            QueryCategory, DiagnosticSeverity.Error, isEnabledByDefault: true);

        /// <summary>ENDFRAME010: Query 컴포넌트가 unmanaged 타입이 아님.</summary>
        public static readonly DiagnosticDescriptor InvalidQueryComponent = new DiagnosticDescriptor(
            "ENDFRAME010",
            "Query 컴포넌트는 unmanaged 타입이어야 합니다",
            "'{0}'은(는) Query 컴포넌트로 사용할 수 없는 타입입니다",
            QueryCategory, DiagnosticSeverity.Error, isEnabledByDefault: true);
    }
}
