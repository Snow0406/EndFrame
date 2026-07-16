// BurstForEachInfo.cs — BurstForEach 호출 분석 결과 데이터 모델
// LambdaAnalyzer가 추출하고, CodeEmitter가 소비한다.

using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EndFrame.SourceGen
{
    /// <summary>
    /// 하나의 BurstForEach 호출에 대한 분석 결과.
    /// </summary>
    public sealed class BurstForEachInfo
    {
        /// <summary>소속 클래스의 네임스페이스.</summary>
        public string Namespace { get; set; } = "";

        /// <summary>소속 클래스명 (가장 안쪽).</summary>
        public string ClassName { get; set; } = "";

        /// <summary>고유 ID (줄 번호 기반, e.g., "L42").</summary>
        public string UniqueId { get; set; } = "";

        /// <summary>람다 파라미터에서 추출한 컴포넌트 목록.</summary>
        public List<ComponentParam> Components { get; set; } = new List<ComponentParam>();

        /// <summary>람다에서 캡처한 외부 변수 목록.</summary>
        public List<CapturedVar> CapturedVars { get; set; } = new List<CapturedVar>();

        /// <summary>람다 본문 텍스트 (statements만, 중괄호 제외).</summary>
        public string LambdaBodyText { get; set; } = "";

        /// <summary>첫 번째 파라미터가 Entity인지 여부.</summary>
        public bool HasEntity { get; set; }

        /// <summary>BurstForEach의 receiver 표현식 (query builder chain).</summary>
        public string QueryExpression { get; set; } = "";

        /// <summary>IJobParallelFor 기반 병렬 실행 요청인지 여부.</summary>
        public bool IsParallel { get; set; }

        /// <summary>호출된 API 이름.</summary>
        public string MethodName => IsParallel ? "BurstForEachParallel" : "BurstForEach";

        /// <summary>포함하는 타입 계층 (중첩 클래스 지원, 바깥→안쪽 순서).</summary>
        public List<string> ContainingTypes { get; set; } = new List<string>();

        /// <summary>원본 표현식 문장 전체 (ExecuteUpdate 생성용).</summary>
        public string OriginalStatementText { get; set; } = "";

        /// <summary>원본 표현식의 시작 줄 (0-based).</summary>
        public int StartLine { get; set; }
    }

    /// <summary>
    /// 람다 파라미터에서 추출한 컴포넌트 정보.
    /// </summary>
    public sealed class ComponentParam
    {
        /// <summary>짧은 타입명 (e.g., "Position").</summary>
        public string TypeName { get; set; } = "";

        /// <summary>fully qualified 타입명 (e.g., "global::MyGame.Position").</summary>
        public string FullTypeName { get; set; } = "";

        /// <summary>파라미터 이름 (e.g., "pos").</summary>
        public string ParamName { get; set; } = "";

        /// <summary>읽기 전용 여부 (in 키워드).</summary>
        public bool IsReadOnly { get; set; }
    }

    /// <summary>
    /// 람다에서 캡처한 변수 정보.
    /// </summary>
    public sealed class CapturedVar
    {
        /// <summary>변수 이름.</summary>
        public string Name { get; set; } = "";

        /// <summary>짧은 타입명 (e.g., "float").</summary>
        public string TypeName { get; set; } = "";

        /// <summary>fully qualified 타입명.</summary>
        public string FullTypeName { get; set; } = "";
    }

    /// <summary>
    /// 하나의 SystemBase 서브클래스에 대한 분석 결과.
    /// 여러 BurstForEach 호출과 OnUpdate 메서드 본문 정보를 포함.
    /// </summary>
    public sealed class SystemClassInfo
    {
        public string Namespace { get; set; } = "";
        public string ClassName { get; set; } = "";
        public bool CanAccessSystemBaseInternals { get; set; }
        public List<string> UsingDirectives { get; set; } = new List<string>();
        public List<string> ContainingTypes { get; set; } = new List<string>();
        public List<BurstForEachInfo> BurstCalls { get; set; } = new List<BurstForEachInfo>();

        /// <summary>OnUpdate 메서드 본문의 각 statement 텍스트.</summary>
        public List<StatementInfo> OnUpdateStatements { get; set; } = new List<StatementInfo>();
    }

    /// <summary>
    /// OnUpdate 내 개별 statement 정보.
    /// </summary>
    public sealed class StatementInfo
    {
        /// <summary>statement 원문.</summary>
        public string Text { get; set; } = "";

        /// <summary>BurstForEach 호출 정보 (없으면 null → 그대로 복사).</summary>
        public BurstForEachInfo BurstCall { get; set; }

        /// <summary>statement 시작 줄 (0-based).</summary>
        public int StartLine { get; set; }
    }
}
