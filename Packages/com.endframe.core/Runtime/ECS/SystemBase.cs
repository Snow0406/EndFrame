// SystemBase.cs — ECS 시스템 기본 클래스
// World에 등록되어 Update 루프에서 순차 실행

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// ECS 시스템의 추상 기본 클래스. <br/>
    /// World.AddSystem()으로 등록하면 World.Update()에서 순차 실행된다.<br/><br/>
    /// 생명주기:<br/>
    /// 1. OnCreate(World) — 시스템 등록 시 1회 호출<br/>
    /// 2. OnUpdate(World) — 매 프레임 호출<br/>
    /// 3. OnDestroy() — World.Dispose() 시 1회 호출
    /// </summary>
    public abstract class SystemBase
    {
        /// <summary>
        /// 시스템이 World에 등록될 때 1회 호출된다.
        /// Query 생성, 리소스 초기화 등을 수행.
        /// </summary>
        public virtual void OnCreate(World world) { }

        /// <summary>
        /// 매 프레임 호출된다. 주요 로직을 구현.
        /// </summary>
        public abstract void OnUpdate(World world);

        /// <summary>
        /// World가 Dispose될 때 1회 호출된다.
        /// 리소스 정리 등을 수행.
        /// </summary>
        public virtual void OnDestroy() { }

        /// <summary>
        /// World.Update()에서 호출되는 실행 진입점.<br/>
        /// Source Generator가 이 메서드를 override하여 BurstForEach 호출을<br/>
        /// Burst 컴파일된 FunctionPointer 호출로 대체한다.<br/>
        /// Source Generator 미적용 시 OnUpdate()로 fallback.
        /// </summary>
        protected internal virtual void ExecuteUpdate(World world)
        {
            OnUpdate(world);
        }
    }
}
