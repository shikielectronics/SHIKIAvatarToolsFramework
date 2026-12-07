using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace SHIKI.UI
{
    public sealed class ShikiTable : VisualElement
    {
        private readonly Dictionary<Column, Comparison<object>> m_Comparisons =
            new Dictionary<Column, Comparison<object>>();
        private readonly List<object> m_Source = new List<object>();
        private readonly List<object> m_Rows = new List<object>();
        private readonly List<int> m_Order = new List<int>();

        public ShikiTable(string emptyText = "No items")
        {
            AddToClassList("shiki-table");
            ListView = new MultiColumnListView
            {
                itemsSource = m_Rows,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                fixedItemHeight = 28f,
                selectionType = SelectionType.Single,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None
            };
            ListView.AddToClassList("shiki-table__list");
            ListView.columns.stretchMode = Columns.StretchMode.Grow;
            Add(ListView);
            EmptyState = new VisualElement { pickingMode = PickingMode.Ignore };
            EmptyState.AddToClassList("shiki-table__empty");
            if (!string.IsNullOrEmpty(emptyText))
                EmptyState.Add(new Label(emptyText) { pickingMode = PickingMode.Ignore });
            Add(EmptyState);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(_ => ListView.columnSortingChanged -= OnSortingChanged);
        }

        public MultiColumnListView ListView { get; }
        public VisualElement EmptyState { get; }

        /// <summary>Adds a virtualized column. Its bind callbacks can read the current visual order with GetItemAt.</summary>
        public void AddColumn(Column column, Comparison<object> comparison = null)
        {
            if (column == null)
                throw new ArgumentNullException(nameof(column));
            if (string.IsNullOrEmpty(column.name) || ListView.columns.Any(existing => existing.name == column.name))
                throw new ArgumentException("A table column needs a unique name.", nameof(column));

            column.sortable = comparison != null;
            if (comparison != null)
                m_Comparisons.Add(column, comparison);
            ListView.columns.Add(column);
            ListView.sortingEnabled = m_Comparisons.Count > 0;
        }

        public object GetItemAt(int index) => m_Rows[index];

        /// <summary>Copies the supplied rows in their original order and applies the current column sort.</summary>
        public void SetItems(IList items)
        {
            ListView.ClearSelection();
            m_Source.Clear();
            if (items != null)
            {
                foreach (var item in items)
                    m_Source.Add(item);
            }
            RebuildRows();
            EmptyState.style.display = m_Rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            ListView.columnSortingChanged += OnSortingChanged;
            OnSortingChanged();
        }

        private void OnSortingChanged()
        {
            var selected = new HashSet<int>(ListView.selectedIndices
                .Where(index => index >= 0 && index < m_Order.Count).Select(index => m_Order[index]));
            RebuildRows();
            var newSelection = Enumerable.Range(0, m_Order.Count).Where(index => selected.Contains(m_Order[index]));
            ListView.SetSelectionWithoutNotify(newSelection);
        }

        private void RebuildRows()
        {
            var sorts = new List<(Comparison<object> compare, bool descending)>();
            foreach (var sort in ListView.sortedColumns)
            {
                var column = sort.column;
                if (column != null && m_Comparisons.TryGetValue(column, out var comparison))
                    sorts.Add((comparison, sort.direction == SortDirection.Descending));
            }

            m_Order.Clear();
            for (var i = 0; i < m_Source.Count; i++)
                m_Order.Add(i);
            if (sorts.Count > 0)
            {
                m_Order.Sort((left, right) =>
                {
                    foreach (var (compare, descending) in sorts)
                    {
                        var result = descending ? compare(m_Source[right], m_Source[left]) :
                            compare(m_Source[left], m_Source[right]);
                        if (result != 0)
                            return result;
                    }
                    return left.CompareTo(right);
                });
            }

            m_Rows.Clear();
            foreach (var index in m_Order)
                m_Rows.Add(m_Source[index]);
            ListView.RefreshItems();
        }
    }
}
