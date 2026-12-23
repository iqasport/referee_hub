using System;
using System.Collections.Generic;

using System.IO;
using System.IO.Pipes;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands.Export;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ManagementHub.Processing.Export;

public static class ExportExtensions
{
	/// <summary>
	/// Processes an async enumerable <paramref name="source"/>, applying the <paramref name="selector"/> over every element
	/// and writing the resulting value as rows of a CSV file.
	/// The CSV content is written into a pipe stream that can be read by another thread.
	/// </summary>
	/// <param name="source">Source collection.</param>
	/// <param name="selector">Selector applied over each element to convert data to output schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="logger">Optional logger to log exceptions.</param>
	/// <typeparam name="TSource"></typeparam>
	/// <typeparam name="TOutput"></typeparam>
	/// <returns>A stream with the CSV contents.</returns>
	public static Stream ExportAsyncEnumerableAsCsv<TSource, TOutput>(this IAsyncEnumerable<TSource> source, Func<TSource, TOutput> selector, CancellationToken cancellationToken = default, ILogger? logger = null)
	{
		var writeStream = new AnonymousPipeServerStream(PipeDirection.Out);
		var readStream = new AnonymousPipeClientStream(PipeDirection.In, writeStream.GetClientHandleAsString());
		var csvStream = CsvHelper.CsvWriter.Create(new StreamWriter(writeStream), new CsvHelper.CsvWriterOptions
		{
			FormatProvider = CultureInfo.InvariantCulture,
		});

		_ = Task.Run(async () =>
		{
			try
			{
				csvStream.WriteHeader<TOutput>();
				await foreach (var item in source)
				{
					cancellationToken.ThrowIfCancellationRequested();
					await csvStream.EndRecordAsync(cancellationToken);
					csvStream.WriteRecord<TOutput>(selector(item));
				}

				await csvStream.FlushAsync();
			}
			catch (OperationCanceledException cex)
			{
				logger?.LogWarning(-0x2f01cd00, cex, "Cancellation was requested while exporting data to CSV.");
			}
			catch (Exception ex)
			{
				logger?.LogError(-0x2f01ccff, ex, "Error occurred while exporting data to CSV.");
			}
			finally
			{
				await csvStream.DisposeAsync();
				await writeStream.DisposeAsync();
			}
		});

		return readStream;
	}

	public static IServiceCollection AddExportProcessors(this IServiceCollection services)
	{
		services.AddScoped<IExportRefereesToCsv, ExportRefereesToCsv>();
		services.AddScoped<IExportTeamsToCsv, ExportTeamsToCsv>();

		return services;
	}
}
