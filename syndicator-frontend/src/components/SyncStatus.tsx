import React from "react"
import type { SyncStatus as SyncStatusType } from "models"
import { Space, Typography } from "antd"
import { Success, Error, Warning } from "components"

export type SyncStatusProps = {
	status: SyncStatusType|null
	compact?: boolean
}

export const SyncStatus: React.FC<SyncStatusProps> = ({ status, compact }) => (
	<>
		<Typography>
			{compact ? (
				<Space>
					<Typography.Text italic>{status?.syncTime.toLocaleDateString("en-GB") ?? "Unsynced"}</Typography.Text>
					{status ? (
						status.status ? <Success /> : <Error message={status.error} tooltip />
					) : <Warning />}
				</Space>
			) : (
				<pre>
					{status ? (
						<>
							Latest sync at {status.syncTime.toLocaleString("en-GB")}
							{status.status ? (
								<>
									{" was "}
									<Success message="successful" />
								</>
							) : (
								<>
									{" "}
									<Error message="failed" />
								</>
							)}.
						</>
					) : (
						<>
							Feed hasn&apos;t been synced yet <Warning />
						</>
					)}
				</pre>
			)}
		</Typography>
		{!compact && status?.error ? (<Typography><pre>{status.error}</pre></Typography>) : (<></>)}
	</>
)