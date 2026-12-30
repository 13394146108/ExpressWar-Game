using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 选关世界地图数据（马里奥惊奇式：节点 + 连线，前段直线、后段分支）。
///
/// 数据来自 Resources/LevelMap.json：
///   nodes：关卡节点。id 唯一；levelId 对应 LevelDatabase 中的关卡；x/y 是地图平面坐标；start 标记出生节点。
///   edges：节点连线（双向可行走），a/b 是节点 id。
///
/// 角色只能沿连线移动到相邻节点；进入关卡时把节点的 levelId 交给 LevelManager，
/// 游戏场景里的 JsonMapLoader（Json Source = CurrentLevel）按该 Id 读取对应地图 JSON。
/// </summary>
[Serializable]
public class LevelMapData
{
    [Serializable]
    public class Node
    {
        public int id = 1;
        public int levelId = 1;
        public string name = "关卡 1";
        public float x;
        public float y;
        public bool start;
    }

    [Serializable]
    public class Edge
    {
        public int a;
        public int b;
    }

    public const string ResourcePath = "LevelMap";

    public string mapName = "世界 1";
    public List<Node> nodes = new List<Node>();
    public List<Edge> edges = new List<Edge>();

    private Dictionary<int, List<Node>> adjacency;

    /// <summary>从 Resources 读取并校验地图；失败返回 null 并输出错误。</summary>
    public static LevelMapData LoadFromResources()
    {
        var asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null)
        {
            Debug.LogError($"[LevelMap] 未找到 Resources/{ResourcePath}.json。");
            return null;
        }

        LevelMapData data;
        try
        {
            data = JsonUtility.FromJson<LevelMapData>(asset.text);
        }
        catch (Exception exception)
        {
            Debug.LogError($"[LevelMap] JSON 解析失败：{exception.Message}");
            return null;
        }

        if (data == null || data.nodes == null || data.nodes.Count == 0)
        {
            Debug.LogError("[LevelMap] JSON 中没有节点。");
            return null;
        }

        var ids = new HashSet<int>();
        foreach (Node node in data.nodes)
        {
            if (!ids.Add(node.id))
            {
                Debug.LogError($"[LevelMap] 节点 id {node.id} 重复。");
                return null;
            }
        }

        if (data.edges != null)
        {
            foreach (Edge edge in data.edges)
            {
                if (!ids.Contains(edge.a) || !ids.Contains(edge.b))
                {
                    Debug.LogError($"[LevelMap] 连线 {edge.a}-{edge.b} 引用了不存在的节点。");
                    return null;
                }
            }
        }

        data.BuildAdjacency();
        return data;
    }

    public Node FindNode(int id)
    {
        foreach (Node node in nodes)
            if (node.id == id)
                return node;
        return null;
    }

    /// <summary>出生节点；没有 start 标记时用第一个节点。</summary>
    public Node StartNode
    {
        get
        {
            foreach (Node node in nodes)
                if (node.start)
                    return node;
            return nodes[0];
        }
    }

    public IReadOnlyList<Node> Neighbors(int id)
    {
        if (adjacency == null)
            BuildAdjacency();
        return adjacency.TryGetValue(id, out List<Node> list) ? list : Array.Empty<Node>();
    }

    private void BuildAdjacency()
    {
        adjacency = new Dictionary<int, List<Node>>();
        foreach (Node node in nodes)
            adjacency[node.id] = new List<Node>();

        if (edges == null)
            return;

        foreach (Edge edge in edges)
        {
            Node a = FindNode(edge.a);
            Node b = FindNode(edge.b);
            if (a == null || b == null)
                continue;
            adjacency[a.id].Add(b);
            adjacency[b.id].Add(a);
        }
    }
}