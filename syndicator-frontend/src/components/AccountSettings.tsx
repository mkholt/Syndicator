import React from "react"
import { Button, Flex, Popconfirm, Typography } from "antd"
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { SessionContext, useApi } from "lib"
import { SignInButton } from "./SignInButton"

interface Account {
	id: string
	displayName: string
	email?: string
	administrator: boolean
	status: "Pending" | "Active" | "Suspended"
}

function AccessManagement() {
	const { userId, registrationMode } = React.useContext(SessionContext)
	const api = useApi()
	const cache = useQueryClient()
	const path = "auth/admin/accounts"
	const accounts = useQuery({ queryKey: [path], queryFn: () => api<Account[]>({ path }) })
	const invite = useMutation({
		mutationFn: () => api<{ code: string }>({ path: "auth/admin/invitations", method: "POST" })
	})
	const change = useMutation({
		mutationFn: (action: string) => api({ path: `${path}/${action}`, method: "PUT" }),
		onSuccess: () => cache.invalidateQueries({ queryKey: [path] })
	})
	return (
		<Flex vertical gap="small">
			<Typography.Title level={5}>Manage access</Typography.Title>
			Registration: {registrationMode}
			{registrationMode === "InviteOnly" && (
				<Button loading={invite.isPending} onClick={() => invite.mutate()}>
					Create invitation
				</Button>
			)}
			{invite.data && (
				<Typography.Paragraph copyable={{ text: invite.data.code }}>
					Single use, valid for 24 hours: {invite.data.code}
				</Typography.Paragraph>
			)}
			{(accounts.isError || change.isError || invite.isError) && (
				<span role="alert">Could not manage access. Try again.</span>
			)}
			{accounts.data
				?.filter((a) => a.id !== userId)
				.map((a) => (
					<div key={a.id}>
						<strong>{a.displayName}</strong> {a.email} · {a.status} {a.administrator && "· Admin"}
						<div>
							<small>{a.id}</small>
						</div>
						<Flex gap="small">
							{[
								a.status === "Active" ? "suspend" : "activate",
								...(a.status === "Active" ? [a.administrator ? "demote" : "promote"] : [])
							].map((action) => (
								<Popconfirm
									key={action}
									title={`Confirm ${action} for ${a.displayName}?`}
									onConfirm={() => change.mutate(`${a.id}/${action}`)}
								>
									<Button disabled={change.isPending}>{action}</Button>
								</Popconfirm>
							))}
						</Flex>
					</div>
				))}
		</Flex>
	)
}

export function AccountSettings() {
	const { administrator, identities, name } = React.useContext(SessionContext)
	const api = useApi()
	const exit = useMutation({
		mutationFn: (id?: string) =>
			id ? api({ path: `auth/identities/${id}`, method: "DELETE" }) : api({ path: "auth/logout", method: "POST" }),
		onSuccess: () => location.replace("/")
	})
	return (
		<Flex vertical gap="small">
			<strong>{name}</strong>
			<Button onClick={() => exit.mutate(undefined)}>Sign out</Button>
			{identities.map((i) => (
				<Flex key={i.id} justify="space-between" align="center">
					{i.provider} · {i.id.slice(0, 8)}
					{identities.length > 1 && (
						<Popconfirm title="Remove this login and sign out all sessions?" onConfirm={() => exit.mutate(i.id)}>
							<Button danger>Unlink</Button>
						</Popconfirm>
					)}
				</Flex>
			))}
			{exit.isError && <span role="alert">Could not update session. Keep at least one configured login.</span>}
			<SignInButton />
			{administrator && <AccessManagement />}
		</Flex>
	)
}
