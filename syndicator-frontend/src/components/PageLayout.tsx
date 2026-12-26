import React from "react"
import { Layout } from "antd"
import { PageHeader } from "./PageHeader"
import styles from "./PageLayout.module.css"

const { Header, Content } = Layout

export type PageLayoutProps = {
	header?: React.ReactNode
	children: React.ReactNode
}

export const PageLayout = ({ header, children }: PageLayoutProps) => {
	return (
		<Layout>
			<Header className={styles.header}>
				{header ?? <PageHeader />}
			</Header>
			<Content className={styles.content}>
				<div className={styles.body}>
					{children}
				</div>
			</Content>
		</Layout>
	)
}