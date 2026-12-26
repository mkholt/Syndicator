import React from "react"
import { Layout } from "antd"
import { PageHeader } from "./PageHeader"
import { header as headerClass, content, body } from "./PageLayout.module.css"

const { Header, Content } = Layout

export type PageLayoutProps = {
	header?: React.ReactNode
	children: React.ReactNode
}

export const PageLayout = ({ header, children }: PageLayoutProps) => {
	return (
		<Layout>
			<Header data-reader-chrome className={headerClass}>
				{header ?? <PageHeader />}
			</Header>
			<Content className={content}>
				<div className={body}>{children}</div>
			</Content>
		</Layout>
	)
}
