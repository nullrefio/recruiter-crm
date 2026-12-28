import { useEffect, useState } from 'react'

/** The value, `delay` ms after it last changed. Used so a preview is not requested on every keystroke. */
export function useDebounced<T>(value: T, delay = 500): T {
  const [debounced, setDebounced] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay)
    return () => clearTimeout(timer)
  }, [value, delay])
  return debounced
}
