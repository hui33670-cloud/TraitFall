using UnityEngine;
using UnityEngine.Pool;

namespace kgsh
{
    /// <summary>
    /// 프리팹 하나로 Component 풀을 만드는 얇은 래퍼. 실제 저장/이중반환 체크/최대 크기 관리는
    /// Unity 내장 <see cref="UnityEngine.Pool.ObjectPool{T}"/>에 위임하고,
    /// Instantiate/SetActive 반복 코드만 감춘다.
    /// </summary>
    /// <typeparam name="T">풀링할 컴포넌트 타입.</typeparam>
    /// <remarks>
    /// 사용법:
    /// <code>
    /// var pool = new Pooling&lt;UIMsgBox&gt;(msgBoxPrefab, msgBoxField);
    /// var view = pool.Get();          // 있으면 재사용(SetActive(true)), 없으면 Instantiate
    /// view.Setup(request);
    /// ...
    /// pool.Release(view);             // Destroy 대신 SetActive(false) 후 반환
    /// </code>
    /// 씬이 바뀌어 프리팹/부모가 통째로 파괴될 때는 새 풀 인스턴스를 만들어 교체하면 된다
    /// (이전 풀은 참조를 놓으면 GC가 정리한다).
    /// </remarks>
    public class Pooling<T> where T : Component
    {
        readonly ObjectPool<T> _pool;
        readonly T _prefab;
        readonly Transform _defaultParent;

        /// <summary>풀에 대기 중인(비활성) 인스턴스 개수.</summary>
        public int PooledCount => _pool.CountInactive;

        /// <param name="prefab">풀이 비었을 때 Instantiate할 프리팹.</param>
        /// <param name="defaultParent">Get에 parent를 안 넘겼을 때 쓸 기본 부모(새로 만들 때도 이 밑에 생성됨). 없으면 null(루트).</param>
        /// <param name="defaultCapacity">풀이 미리 확보해 두는 용량.</param>
        /// <param name="maxSize">풀에 보관할 최대 개수. 넘치면 반환된 인스턴스를 그냥 파괴한다.</param>
        public Pooling(T prefab, Transform defaultParent = null, int defaultCapacity = 10, int maxSize = 10000)
        {
            _prefab = prefab;
            _defaultParent = defaultParent;

            _pool = new ObjectPool<T>(
                CreateInstance,
                instance => instance.gameObject.SetActive(true),
                instance => instance.gameObject.SetActive(false),
                DestroyInstance,
                true,
                defaultCapacity,
                maxSize);
        }

        /// <summary>
        /// 재사용 가능한 인스턴스가 있으면 꺼내 활성화하고, 없으면 새로 Instantiate한다.
        /// prefab이 null이면 아무것도 하지 않고 null을 반환한다.
        /// </summary>
        public T Get(Transform parent = null)
        {
            if (_prefab == null)
                return null;

            var instance = _pool.Get();

            var targetParent = parent != null ? parent : _defaultParent;
            if (targetParent != null)
                instance.transform.SetParent(targetParent, false);

            return instance;
        }

        /// <summary>Destroy하지 않고 비활성화해서 풀에 되돌린다. 이미 반환된 인스턴스를 다시 넘기면 경고를 남긴다(이중반환 방지).</summary>
        public void Release(T instance)
        {
            if (instance == null)
                return;

            _pool.Release(instance);
        }

        /// <summary>풀에 보관 중인 인스턴스를 전부 파괴하고 비운다.</summary>
        public void Clear()
        {
            _pool.Clear();
        }

        T CreateInstance()
        {
            return _defaultParent != null
                ? Object.Instantiate(_prefab, _defaultParent)
                : Object.Instantiate(_prefab);
        }

        static void DestroyInstance(T instance)
        {
            if (instance != null)
                Object.Destroy(instance.gameObject);
        }
    }
}
