import React from 'react'
import { ItemView, PageHeader } from 'components'

export const AllItems = () => <ItemView filters={{}} header={<PageHeader>All articles</PageHeader>} />
export const UnreadItems = () => <ItemView filters={{filter: 'unread'}} header={<PageHeader>Unread</PageHeader>} />
export const StarredItems = () => <ItemView filters={{filter: 'starred'}} header={<PageHeader>Starred</PageHeader>} />
