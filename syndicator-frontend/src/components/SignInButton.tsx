import React from 'react'
import { SessionContext } from 'lib/auth'
import { Button, Flex, Input } from 'antd'

export const SignInButton = () => {
	const {providers, csrf, userId} = React.useContext(SessionContext)
	if (!providers.length) return <p>Sign in is unavailable. No providers configured.</p>
	return <form method="post">
		<input type="hidden" name="__RequestVerificationToken" value={csrf} />
		<Flex vertical gap="small">
			{!userId && <Input type="password" name="code" autoComplete="off" aria-label="Invitation or setup code"
				placeholder="Invitation or setup code (optional)" />}
			{providers.map(p => <Button key={p.id} size="large" htmlType="submit"
				formAction={`/api/auth/${userId ? 'link' : 'login'}/${p.id}`}>
				{userId ? 'Link' : 'Sign in with'} {p.name}
			</Button>)}
		</Flex>
	</form>
}
