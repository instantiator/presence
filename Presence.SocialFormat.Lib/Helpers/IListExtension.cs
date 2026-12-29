namespace Presence.SocialFormat.Lib.Helpers;

/// <summary>Gives any list the <c>AddRange</c> that <see cref="List{T}"/> has.</summary>
internal static class IListExtension
{
    public static void AddRange<T>(this IList<T> list, IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(items);

        if (list is List<T> asList)
        {
            asList.AddRange(items);
        }
        else
        {
            foreach (var item in items)
            {
                list.Add(item);
            }
        }
    }
}