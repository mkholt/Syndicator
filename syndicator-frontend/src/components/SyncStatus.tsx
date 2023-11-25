import React from "react"
import type { SyncStatus as SyncStatusType } from "models"
import { Typography } from "antd"
import { Success, Error, Warning } from "components"

export type SyncStatusProps = {
	status?: SyncStatusType
}

export const SyncStatus: React.FC<SyncStatusProps> = ({ status }) => (
	<>
		<Typography>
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
		</Typography>
		{status?.error ? (<Typography><pre>{status.error}</pre></Typography>) : (<></>)}
	</>
)