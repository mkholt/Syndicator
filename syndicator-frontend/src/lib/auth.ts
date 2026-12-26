import { createContext } from "react"

export interface Session {
	csrf: string
	userId?: string
	name?: string
	administrator: boolean
	registrationMode?: "InviteOnly" | "Open" | "Disabled" | "ApprovalRequired"
	providers: Provider[]
	identities: { id: string; provider: string }[]
}

export const SessionContext = createContext<Session>({ csrf: "", administrator: false, providers: [], identities: [] })

export interface Provider {
	id: string
	settings: Record<string, string>
}

export interface ProviderProps {
	settings: Provider["settings"]
	nonce: string
	link: boolean
	complete: (credentials: Record<string, string>) => void
	fail: () => void
}
