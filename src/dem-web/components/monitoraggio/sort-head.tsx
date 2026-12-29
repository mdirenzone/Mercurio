import type { ReactNode } from "react";
import { nextSort, type Sort, type TableColumn } from "@/lib/monitoring-table";

export function SortHead<T>({
  column,
  sort,
  onSort,
  children,
}: {
  column: TableColumn<T>;
  sort: Sort | null;
  onSort: (next: Sort) => void;
  children?: ReactNode;
}) {
  if (!column.value || column.unsortable) {
    return (
      <th scope="col">
        {column.label}
        {children}
      </th>
    );
  }
  const direction = sort?.id === column.id ? sort.direction : null;
  return (
    <th scope="col" aria-sort={direction === null ? "none" : direction === "asc" ? "ascending" : "descending"}>
      <button type="button" className="mon-sort" onClick={() => onSort(nextSort(sort, column.id))}>
        {column.label}
      </button>
      {children}
    </th>
  );
}
