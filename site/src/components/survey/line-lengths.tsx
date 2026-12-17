import { lineLimitOf, type LineLengths as Lengths } from '../../editorconfig/survey.ts';

import { Axis, Bar, Chart, Heading4, Limit, SmallNote } from './parts.ts';

/** The histogram of the line lengths, with the proposed limit marked. */
export function LineLengths({ lengths }: { lengths: Lengths }) {
	const limit = lineLimitOf(lengths);
	const buckets = [...lengths.counts, lengths.over];
	const tallest = Math.max(...buckets, 1);
	const first = lengths.bucket;

	const label =
		limit === null
			? 'Histogram of estimated line lengths in columns. The counts give no 99th percentile, so no limit is proposed'
			: `Histogram of estimated line lengths in columns. 99% of lines are ${limit.p99} columns or shorter and the proposed limit is ${limit.limit}`;

	return (
		<div>
			<Heading4>Estimated line lengths</Heading4>

			<div role="img" aria-label={label}>
				<Chart>
					{buckets.map((count, index) => (
						<Bar
							key={index}
							$height={(count / tallest) * 100}
							$over={index === lengths.counts.length || (limit !== null && index * first >= limit.limit)}
						/>
					))}

					{limit !== null && limit.limit <= lengths.counts.length * first && (
						<Limit $at={(limit.limit / first / buckets.length) * 100} aria-hidden="true">
							<span>Limit {limit.limit}</span>
						</Limit>
					)}
				</Chart>

				<Axis aria-hidden="true">
					{buckets.map((_, index) => (
						<span key={index}>{index === lengths.counts.length ? `${index * first}+` : index % 2 === 0 ? index * first : ''}</span>
					))}
				</Axis>
			</div>

			<SmallNote>
				{limit === null
					? 'The survey could not estimate the 99th percentile, so no limit is proposed.'
					: `The survey estimates that 99% of lines are ${limit.p99} columns or shorter, so the proposed limit is ${limit.limit}. Tabs and wide characters can affect the estimate.`}
			</SmallNote>
		</div>
	);
}
