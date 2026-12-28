export function Pager({
  pageNumber,
  totalPages,
  totalItems,
  onPage,
}: {
  pageNumber: number
  totalPages: number
  totalItems: number
  onPage: (page: number) => void
}) {
  if (totalPages <= 1) {
    return <p className="pager-note">{totalItems === 1 ? '1 result' : `${totalItems} results`}</p>
  }
  return (
    <nav className="pager" aria-label="Pagination">
      <button
        type="button"
        className="btn"
        disabled={pageNumber <= 1}
        onClick={() => onPage(pageNumber - 1)}
      >
        Previous
      </button>
      <span aria-live="polite">
        Page {pageNumber} of {totalPages} ({totalItems} results)
      </span>
      <button
        type="button"
        className="btn"
        disabled={pageNumber >= totalPages}
        onClick={() => onPage(pageNumber + 1)}
      >
        Next
      </button>
    </nav>
  )
}
