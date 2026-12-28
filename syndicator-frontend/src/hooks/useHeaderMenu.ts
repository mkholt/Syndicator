import type { ReactElement } from "react"
import { useOutletContext } from "react-router-dom"

export const useHeaderMenu = () => useOutletContext<{ headerMenu: ReactElement | null }>().headerMenu
