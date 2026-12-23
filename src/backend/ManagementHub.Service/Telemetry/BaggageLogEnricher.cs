using Microsoft.Extensions.Diagnostics.Enrichment;
using OpenTelemetry;

namespace ManagementHub.Service.Telemetry;

public class BaggageLogEnricher : ILogEnricher
{
	private readonly string baggageKey;

	public BaggageLogEnricher(string baggageKey)
	{
		this.baggageKey = baggageKey;
	}

	public void Enrich(IEnrichmentTagCollector bag)
	{
		var value = Baggage.GetBaggage(this.baggageKey);
		if (value != null)
		{
			bag.Add(this.baggageKey, value);
		}
	}
}
