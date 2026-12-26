import React from 'react'
import { Outlet, useLocation } from 'react-router-dom'
import { useIsAuthenticated, useMsal } from '@azure/msal-react'
import { Navigation, SignInPage } from 'components'
import { Button, ConfigProvider, Drawer, Grid, Layout as AntLayout, Select, Space, theme } from 'antd'
import useLocalStorageState from 'use-local-storage-state'

export const Layout = () => {
	const signedIn = useIsAuthenticated()
	const {instance} = useMsal()
	const [mode, setMode] = useLocalStorageState('theme', {defaultValue: 'system'})
	const [size, setSize] = useLocalStorageState('textSize', {defaultValue: 18})
	const [open, setOpen] = React.useState(false)
	const location = useLocation()
	const wide = Grid.useBreakpoint().lg
	const media = React.useMemo(() => matchMedia('(prefers-color-scheme: dark)'), [])
	const [dark, setDark] = React.useState(media.matches)
	React.useEffect(() => {
		const update = () => setDark(media.matches)
		media.addEventListener('change', update)
		return () => media.removeEventListener('change', update)
	}, [media])
	React.useEffect(() => setOpen(false), [location])
	if (!signedIn) return <SignInPage />
	const night = mode === 'dark' || (mode === 'system' && dark)
	const nav = <>
		<h2 style={{paddingInline: 16}}>Syndicator</h2>
		<Navigation />
		<Space wrap style={{padding: 16}}>
			<Select aria-label="Theme" value={mode} onChange={setMode} options={['system','light','dark'].map(value => ({value}))} />
			<Select aria-label="Article text size" value={size} onChange={setSize} options={[16,18,21,24].map(value => ({value, label: `${value}px`}))} />
			<Button onClick={() => instance.logoutRedirect()}>Sign out</Button>
		</Space>
	</>
	return <ConfigProvider theme={{algorithm: night ? theme.darkAlgorithm : theme.defaultAlgorithm, token: {controlHeight: wide ? 34 : 44}}}>
		<AntLayout hasSider={!!wide} style={{height:'100dvh', colorScheme: night ? 'dark' : 'light', '--text-size': `${size}px`} as React.CSSProperties}>
			{wide ? <AntLayout.Sider theme={night ? 'dark' : 'light'} width={230} style={{overflow:'auto'}}>{nav}</AntLayout.Sider> : <>
				<Button onClick={() => setOpen(true)}>Subscriptions</Button>
				<Drawer open={open} placement="left" onClose={() => setOpen(false)}>{nav}</Drawer>
			</>}
			<Outlet />
		</AntLayout>
	</ConfigProvider>
}
