// QueryAttribute.cs — SystemBase 쿼리 필드 자동 초기화용 마커

using System;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// QueryBuilder 필드에 선언할 컴포넌트 필터를 지정한다.
    /// Source Generator가 기존 수동 OnCreate와 동일한 쿼리 초기화 코드를 생성한다.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class QueryAttribute : Attribute
    {
        /// <summary>반드시 포함할 첫 번째 컴포넌트 타입.</summary>
        public Type ComponentType { get; }

        /// <summary>추가로 반드시 포함할 컴포넌트 타입.</summary>
        public Type[] AdditionalComponentTypes { get; }

        /// <summary>포함하지 않을 컴포넌트 타입.</summary>
        public Type[] Without { get; set; }

        public QueryAttribute(Type componentType, params Type[] additionalComponentTypes)
        {
            ComponentType = componentType;
            AdditionalComponentTypes = additionalComponentTypes;
        }
    }
}
