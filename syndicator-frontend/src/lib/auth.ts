import {createContext} from 'react'

export interface Session {
	csrf: string
	userId?: string
	name?: string
	administrator: boolean
	registrationMode?: 'InviteOnly' | 'Open' | 'Disabled' | 'ApprovalRequired'
	providers: {id: string, name: string}[]
	identities: {id: string, provider: string}[]
}

export const SessionContext = createContext<Session>({csrf: '', administrator: false, providers: [], identities: []})
