using System.Collections.Generic;

// Binary-heap (min-heap) priority queue for better performance than sorting on every Enqueue.
public class PriorityQueue<T>
{
    private struct Node
    {
        public T Item;
        public int Priority;
        public Node(T item, int priority) { Item = item; Priority = priority; }
    }

    private List<Node> heap = new List<Node>();

    public int Count => heap.Count;

    public void Enqueue(T item, int priority)
    {
        heap.Add(new Node(item, priority));
        SiftUp(heap.Count - 1);
    }

    public T Dequeue()
    {
        if (heap.Count == 0) throw new System.InvalidOperationException("PriorityQueue is empty");
        T ret = heap[0].Item;
        int last = heap.Count - 1;
        heap[0] = heap[last];
        heap.RemoveAt(last);
        if (heap.Count > 0) SiftDown(0);
        return ret;
    }

    public bool Contains(T item)
    {
        for (int i = 0; i < heap.Count; i++) if (EqualityComparer<T>.Default.Equals(heap[i].Item, item)) return true;
        return false;
    }

    public void UpdatePriority(T item, int newPriority)
    {
        for (int i = 0; i < heap.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(heap[i].Item, item))
            {
                int old = heap[i].Priority;
                heap[i] = new Node(item, newPriority);
                if (newPriority < old) SiftUp(i); else SiftDown(i);
                break;
            }
        }
    }

    private void SiftUp(int idx)
    {
        while (idx > 0)
        {
            int parent = (idx - 1) >> 1;
            if (heap[idx].Priority < heap[parent].Priority)
            {
                var tmp = heap[parent]; heap[parent] = heap[idx]; heap[idx] = tmp;
                idx = parent;
            }
            else break;
        }
    }

    private void SiftDown(int idx)
    {
        int n = heap.Count;
        while (true)
        {
            int left = (idx << 1) + 1;
            int right = left + 1;
            int smallest = idx;
            if (left < n && heap[left].Priority < heap[smallest].Priority) smallest = left;
            if (right < n && heap[right].Priority < heap[smallest].Priority) smallest = right;
            if (smallest == idx) break;
            var tmp = heap[smallest]; heap[smallest] = heap[idx]; heap[idx] = tmp;
            idx = smallest;
        }
    }
}
