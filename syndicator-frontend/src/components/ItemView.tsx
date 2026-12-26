import React from 'react'
import { Button, Input, Space, Spin } from 'antd'
import { useQueryClient } from '@tanstack/react-query'
import useLocalStorageState from 'use-local-storage-state'
import { useItems } from 'hooks'
import { ItemFilters } from 'hooks/keys'
import { PageLayout, ItemList } from 'components'
import MarkAsReadButton from './MarkAsReadButton'

export function ItemView({filters, header}: {filters: ItemFilters, header: React.ReactNode}) {
	const [search, setSearch] = React.useState('')
	const [unread] = useLocalStorageState('unreadonly', {defaultValue: false})
	const filter = (filters.feedId || filters.tagId) && unread ? 'unread' : filters.filter
	const query = useItems({...filters, filter, search})
	const client = useQueryClient()
	const more = query.isFetchNextPageError ? 'Retry next page' : 'Load more'
	return <PageLayout header={header}>
		<Space wrap className="tools">
			<Input.Search aria-label="Search title or author" placeholder="Title or author" allowClear onSearch={q => setSearch(q.trim())} />
			<MarkAsReadButton itemIds={query.items.filter(i => i.unread).map(i => i.itemId)} onMarked={() => client.invalidateQueries()} />
		</Space>
		{query.isPending && <div role="status"><Spin /> Loading articles…</div>}
		{query.isError && !query.isFetchNextPageError && <div role="alert">Could not load articles. <Button onClick={() => query.refetch()}>Retry</Button></div>}
		{query.data && <ItemList key={JSON.stringify([filter, search])} items={query.items} marks={query.marks} footer={query.hasNextPage &&
			<Button block loading={query.isFetchingNextPage} disabled={query.isFetching} onClick={() => query.fetchNextPage()}>{more}</Button>} />}
	</PageLayout>
}
