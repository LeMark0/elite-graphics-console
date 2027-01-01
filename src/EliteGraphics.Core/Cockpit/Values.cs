using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace EliteGraphics.Core.Cockpit;

/// <summary>A read-only copy that compares by content, so records holding a list do too.</summary>
sealed class ValueList<T> : IReadOnlyList<T>
{
    readonly T[] items;
    ValueList(IEnumerable<T> source)=>items=source.ToArray();
    public static ValueList<T> Of(IEnumerable<T>? source)=>source as ValueList<T>??new ValueList<T>(source??[]);
    public T this[int index]=>items[index];
    public int Count=>items.Length;
    public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    public override bool Equals(object? other)=>other is ValueList<T> list&&items.SequenceEqual(list.items);
    public override int GetHashCode(){var hash=new HashCode();foreach(var item in items)hash.Add(item);return hash.ToHashCode();}
}

/// <summary>The same for a dictionary with text keys. Order does not matter.</summary>
sealed class ValueMap<T> : IReadOnlyDictionary<string,T>
{
    readonly Dictionary<string,T> items;
    ValueMap(IEnumerable<KeyValuePair<string,T>> source)=>items=new(source,StringComparer.Ordinal);
    public static ValueMap<T> Of(IEnumerable<KeyValuePair<string,T>>? source)=>source as ValueMap<T>??new ValueMap<T>(source??[]);
    public T this[string key]=>items[key];
    public IEnumerable<string> Keys=>items.Keys;
    public IEnumerable<T> Values=>items.Values;
    public int Count=>items.Count;
    public bool ContainsKey(string key)=>items.ContainsKey(key);
    public bool TryGetValue(string key,[MaybeNullWhen(false)] out T value)=>items.TryGetValue(key,out value);
    public IEnumerator<KeyValuePair<string,T>> GetEnumerator()=>items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    public override bool Equals(object? other)=>other is ValueMap<T> map&&map.Count==Count&&items.All(x=>map.items.TryGetValue(x.Key,out var value)&&EqualityComparer<T>.Default.Equals(x.Value,value));
    public override int GetHashCode()=>items.Aggregate(Count,(hash,x)=>hash^HashCode.Combine(x.Key,x.Value));
}
