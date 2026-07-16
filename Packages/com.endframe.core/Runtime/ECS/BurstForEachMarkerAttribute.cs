// BurstForEachMarkerAttribute.cs — Source Generator 탐지용 마커
// BurstForEach 메서드에 부착하여 Source Generator가 호출을 감지하도록 한다.

using System;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// BurstForEach 메서드를 표시하는 마커 어트리뷰트.
    /// Source Generator가 이 어트리뷰트가 붙은 메서드 호출을 감지하여
    /// Burst 컴파일된 FunctionPointer 호출로 대체한다.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class BurstForEachMarkerAttribute : Attribute { }
}
