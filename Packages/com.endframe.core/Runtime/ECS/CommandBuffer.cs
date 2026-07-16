// CommandBuffer.cs — 지연 실행 명령 버퍼
// ForEach 순회 중 구조 변경(Create, Destroy, Add, Remove)을 안전하게 수행
// 명령을 리스트에 쌓고, Playback(World)에서 일괄 실행
// 컴포넌트 데이터는 byte[] 버퍼에 저장하여 boxing/GC 오버헤드를 제거

using System;
using System.Collections.Generic;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// 구조 변경 명령의 종류.
    /// </summary>
    internal enum CommandType : byte
    {
        CreateEntity,
        DestroyEntity,
        AddComponent,
        RemoveComponent,
        SetComponent
    }

    /// <summary>
    /// 하나의 지연 실행 명령.
    /// </summary>
    internal struct Command
    {
        public CommandType Type;
        public Entity Entity;
        public ComponentInfo ComponentInfo;
        /// <summary>데이터 버퍼 내 오프셋 (-1이면 데이터 없음).</summary>
        public int DataOffset;
        /// <summary>CreateEntity용: CommandBuffer 내부 signature 인덱스.</summary>
        public int CreateSignatureIndex;
    }

    /// <summary>
    /// 지연 실행 명령 버퍼. ForEach 순회 도중 구조 변경을 안전하게 수행한다.
    ///
    /// 사용 패턴:
    /// 1. ForEach 내에서 buffer.CreateEntity(), buffer.DestroyEntity() 등으로 명령을 쌓는다.
    /// 2. 순회 완료 후 buffer.Playback(world)로 일괄 실행한다.
    /// 3. buffer.Clear()로 버퍼를 초기화한다.
    ///
    /// 컴포넌트 데이터는 내부 byte[] 버퍼에 직접 복사되어 boxing이 발생하지 않는다.
    /// </summary>
    public sealed unsafe class CommandBuffer
    {
        private readonly List<Command> _commands = new();

        // CreateEntity의 컴포넌트 조합을 버퍼별로 한 번만 보관한다.
        // Command에는 배열 참조 대신 signature 인덱스만 기록한다.
        private readonly List<ComponentInfo[]> _createSignatures = new();
        private readonly Dictionary<BitSet, int> _createSignatureIds = new();
        private BitSet _lastCreateSignatureMask;
        private int _lastCreateSignatureIndex = -1;

        // 컴포넌트 데이터를 저장하는 바이트 버퍼 (boxing 제거)
        private byte[] _dataBuffer;
        private int _dataSize;

        // CreateEntity에서 반환할 임시 Entity (Playback 전에는 무효)
        // -1은 Entity.Null용으로 예약하고, -2부터 연속된 ID를 배열 인덱스로 매핑한다.
        // Version에는 Clear 세대를 기록하여 이전 주기의 deferred 핸들이 재사용되지 않게 한다.
        private int _deferredEntityId = -2;
        private int _deferredEntityCount;
        private int _deferredGeneration = 1;
        private Entity[] _deferredToReal = Array.Empty<Entity>();

        public CommandBuffer(int initialDataCapacity = 4096)
        {
            _dataBuffer = new byte[initialDataCapacity];
            _dataSize = 0;
        }

        /// <summary>
        /// 엔티티 생성 명령을 기록한다.
        /// 반환된 Entity는 Playback 전에는 유효하지 않은 임시 핸들이다.
        /// </summary>
        public Entity CreateEntity()
        {
            var mask = new BitSet();
            int signatureIndex;
            if (!TryGetCreateSignature(in mask, out signatureIndex))
                signatureIndex = AddCreateSignature(in mask, Array.Empty<ComponentInfo>());
            return RecordCreateEntity(signatureIndex);
        }

        /// <summary>
        /// 단일 컴포넌트 엔티티 생성 명령을 배열 할당 없이 기록한다.
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);
            int signatureIndex;
            if (!TryGetCreateSignature(in mask, out signatureIndex))
                signatureIndex = AddCreateSignature(in mask, new[] { c1 });
            return RecordCreateEntity(signatureIndex);
        }

        /// <summary>
        /// 2컴포넌트 엔티티 생성 명령을 배열 할당 없이 기록한다.
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1, ComponentInfo c2)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);
            mask.Set(c2.Id);
            int signatureIndex;
            if (!TryGetCreateSignature(in mask, out signatureIndex))
                signatureIndex = AddCreateSignature(in mask, new[] { c1, c2 });
            return RecordCreateEntity(signatureIndex);
        }

        /// <summary>
        /// 3컴포넌트 엔티티 생성 명령을 배열 할당 없이 기록한다.
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1, ComponentInfo c2, ComponentInfo c3)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);
            mask.Set(c2.Id);
            mask.Set(c3.Id);
            int signatureIndex;
            if (!TryGetCreateSignature(in mask, out signatureIndex))
                signatureIndex = AddCreateSignature(in mask, new[] { c1, c2, c3 });
            return RecordCreateEntity(signatureIndex);
        }

        /// <summary>
        /// 4개 이상의 컴포넌트 또는 동적 배열로 엔티티 생성 명령을 기록한다.
        /// 0~3개 위치 인자는 위의 무할당 오버로드를 사용한다.
        /// </summary>
        public Entity CreateEntity(params ComponentInfo[] componentTypes)
        {
            var mask = new BitSet();
            if (componentTypes != null)
            {
                for (int i = 0; i < componentTypes.Length; i++)
                    mask.Set(componentTypes[i].Id);
            }

            int signatureIndex;
            if (!TryGetCreateSignature(in mask, out signatureIndex))
            {
                ComponentInfo[] ownedTypes;
                if (componentTypes == null || componentTypes.Length == 0)
                {
                    ownedTypes = Array.Empty<ComponentInfo>();
                }
                else
                {
                    ownedTypes = new ComponentInfo[componentTypes.Length];
                    Array.Copy(componentTypes, ownedTypes, componentTypes.Length);
                }
                signatureIndex = AddCreateSignature(in mask, ownedTypes);
            }

            return RecordCreateEntity(signatureIndex);
        }

        private Entity RecordCreateEntity(int signatureIndex)
        {
            var deferred = new Entity(_deferredEntityId--, _deferredGeneration);
            _deferredEntityCount++;
            _commands.Add(new Command
            {
                Type = CommandType.CreateEntity,
                Entity = deferred,
                CreateSignatureIndex = signatureIndex,
                DataOffset = -1
            });
            return deferred;
        }

        /// <summary>
        /// 엔티티 삭제 명령을 기록한다.
        /// </summary>
        public void DestroyEntity(Entity entity)
        {
            _commands.Add(new Command
            {
                Type = CommandType.DestroyEntity,
                Entity = entity,
                DataOffset = -1
            });
        }

        /// <summary>
        /// 컴포넌트 추가 명령을 기록한다.
        /// </summary>
        public void AddComponent<T>(Entity entity, T value = default) where T : unmanaged
        {
            var info = ComponentType.Of<T>();
            int offset = WriteData(ref value, info.Size);
            _commands.Add(new Command
            {
                Type = CommandType.AddComponent,
                Entity = entity,
                ComponentInfo = info,
                DataOffset = offset
            });
        }

        /// <summary>
        /// 컴포넌트 제거 명령을 기록한다.
        /// </summary>
        public void RemoveComponent<T>(Entity entity) where T : unmanaged
        {
            _commands.Add(new Command
            {
                Type = CommandType.RemoveComponent,
                Entity = entity,
                ComponentInfo = ComponentType.Of<T>(),
                DataOffset = -1
            });
        }

        /// <summary>
        /// 컴포넌트 값 설정 명령을 기록한다.
        /// </summary>
        public void SetComponent<T>(Entity entity, T value) where T : unmanaged
        {
            var info = ComponentType.Of<T>();
            int offset = WriteData(ref value, info.Size);
            _commands.Add(new Command
            {
                Type = CommandType.SetComponent,
                Entity = entity,
                ComponentInfo = info,
                DataOffset = offset
            });
        }

        /// <summary>
        /// 기록된 명령 수.
        /// </summary>
        public int CommandCount => _commands.Count;

        /// <summary>
        /// 기록된 모든 명령을 순서대로 실행한다.
        /// </summary>
        public void Playback(World world)
        {
            PrepareDeferredMappings();

            fixed (byte* dataPtr = _dataBuffer)
            {
                for (int i = 0; i < _commands.Count;)
                {
                    var cmd = _commands[i];

                    if (cmd.Type == CommandType.CreateEntity)
                    {
                        int runEnd = i + 1;
                        while (runEnd < _commands.Count)
                        {
                            var next = _commands[runEnd];
                            if (next.Type != CommandType.CreateEntity ||
                                next.CreateSignatureIndex != cmd.CreateSignatureIndex)
                                break;
                            runEnd++;
                        }

                        int runCount = runEnd - i;
                        int outputOffset = GetDeferredIndex(cmd.Entity.Id);
                        if (runCount == 1)
                        {
                            _deferredToReal[outputOffset] =
                                CreateEntityFromSignature(world, cmd.CreateSignatureIndex);
                        }
                        else
                        {
                            world.CreateEntities(
                                _deferredToReal,
                                outputOffset,
                                runCount,
                                _createSignatures[cmd.CreateSignatureIndex]);
                        }

                        i = runEnd;
                        continue;
                    }

                    var entity = ResolveEntity(cmd.Entity);

                    switch (cmd.Type)
                    {
                        case CommandType.DestroyEntity:
                            if (world.IsAlive(entity))
                                world.DestroyEntity(entity);
                            break;
                        case CommandType.AddComponent:
                            if (world.IsAlive(entity))
                                world.AddComponentFromBuffer(entity, cmd.ComponentInfo,
                                    cmd.DataOffset >= 0 ? dataPtr + cmd.DataOffset : null);
                            break;
                        case CommandType.RemoveComponent:
                            if (world.IsAlive(entity))
                                world.RemoveComponentDynamic(entity, cmd.ComponentInfo);
                            break;
                        case CommandType.SetComponent:
                            if (world.IsAlive(entity) && cmd.DataOffset >= 0)
                                world.SetComponentFromBuffer(entity, cmd.ComponentInfo,
                                    dataPtr + cmd.DataOffset);
                            break;
                    }

                    i++;
                }
            }
        }

        /// <summary>
        /// 버퍼를 초기화한다.
        /// </summary>
        public void Clear()
        {
            _commands.Clear();
            _deferredEntityId = -2;
            _deferredEntityCount = 0;
            _deferredGeneration = unchecked(_deferredGeneration + 1);
            if (_deferredGeneration == 0)
                _deferredGeneration = 1;
            _dataSize = 0;
        }

        private Entity ResolveEntity(Entity entity)
        {
            if (entity.Id <= -2 && entity.Version == _deferredGeneration)
            {
                long index = -(long)entity.Id - 2;
                if ((ulong)index < (uint)_deferredEntityCount)
                {
                    var real = _deferredToReal[(int)index];
                    if (!real.IsNull)
                        return real;
                }
            }
            return entity;
        }

        private void PrepareDeferredMappings()
        {
            if (_deferredToReal.Length < _deferredEntityCount)
            {
                int capacity = Math.Max(4, _deferredToReal.Length);
                while (capacity < _deferredEntityCount)
                    capacity = checked(capacity * 2);
                _deferredToReal = new Entity[capacity];
            }

            // 반복 Playback에서도 아직 실행되지 않은 Create가 이전 실행의 값을 보지 않게 한다.
            for (int i = 0; i < _deferredEntityCount; i++)
                _deferredToReal[i] = Entity.Null;
        }

        private static int GetDeferredIndex(int deferredEntityId)
        {
            return checked((int)(-(long)deferredEntityId - 2));
        }

        private bool TryGetCreateSignature(in BitSet mask, out int signatureIndex)
        {
            if (_lastCreateSignatureIndex >= 0 && _lastCreateSignatureMask.Equals(mask))
            {
                signatureIndex = _lastCreateSignatureIndex;
                return true;
            }

            if (_createSignatureIds.TryGetValue(mask, out signatureIndex))
            {
                _lastCreateSignatureMask = mask;
                _lastCreateSignatureIndex = signatureIndex;
                return true;
            }

            return false;
        }

        private int AddCreateSignature(in BitSet mask, ComponentInfo[] componentTypes)
        {
            int signatureIndex = _createSignatures.Count;
            _createSignatures.Add(componentTypes);
            _createSignatureIds.Add(mask, signatureIndex);
            _lastCreateSignatureMask = mask;
            _lastCreateSignatureIndex = signatureIndex;
            return signatureIndex;
        }

        private Entity CreateEntityFromSignature(World world, int signatureIndex)
        {
            var componentTypes = _createSignatures[signatureIndex];
            switch (componentTypes.Length)
            {
                case 0:
                    return world.CreateEntity(componentTypes);
                case 1:
                    return world.CreateEntity(componentTypes[0]);
                case 2:
                    return world.CreateEntity(componentTypes[0], componentTypes[1]);
                case 3:
                    return world.CreateEntity(
                        componentTypes[0], componentTypes[1], componentTypes[2]);
                default:
                    return world.CreateEntity(componentTypes);
            }
        }

        private int WriteData<T>(ref T value, int size) where T : unmanaged
        {
            int offset = _dataSize;
            EnsureDataCapacity(_dataSize + size);
            fixed (byte* ptr = _dataBuffer)
            {
                *(T*)(ptr + offset) = value;
            }
            _dataSize += size;
            return offset;
        }

        private void EnsureDataCapacity(int required)
        {
            if (required <= _dataBuffer.Length) return;
            int newSize = _dataBuffer.Length * 2;
            while (newSize < required) newSize *= 2;
            var newBuffer = new byte[newSize];
            Array.Copy(_dataBuffer, newBuffer, _dataSize);
            _dataBuffer = newBuffer;
        }
    }
}
