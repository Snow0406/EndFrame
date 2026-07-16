// DiagnosticDescriptors.cs — Source Generator 진단 메시지 정의

using Microsoft.CodeAnalysis;

namespace EndFrame.SourceGen
{
    public static class Diagnostics
    {
        private const string Category = "EndFrame.Burst";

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
    }
}
