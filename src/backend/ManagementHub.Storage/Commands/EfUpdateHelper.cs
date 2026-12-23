using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace ManagementHub.Storage.Commands;

/// <summary>Applies a collection of property updates using EF Core's update setter builder.</summary>
public static class EfUpdateHelper
{
	public static Task<int> ExecuteUpdateAsync<T>(this IQueryable<T> query, IEnumerable<Action<UpdateSettersBuilder<T>>> setters, CancellationToken cancellationToken)
	{
		var setterActions = setters.ToArray();
		return query.ExecuteUpdateAsync(builder =>
		{
			foreach (var setter in setterActions)
			{
				setter(builder);
			}
		}, cancellationToken);
	}
}
