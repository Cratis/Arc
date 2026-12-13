// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability;
using Cratis.Arc.Availability.Rehearsals;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Declares whom a rehearsal, and its availability overrides, are available for, with the gates of the availability engine.
/// </summary>
/// <remarks>
/// Each call adds a gate, and every gate must hold, as several availability attributes on a part do. The alternatives are the
/// ones of the attributes: <c>AvailableFor</c> with up to three audiences holds for any of them, <c>Available</c> with a block
/// expresses any combination of audiences, exclusions and conditions, and <c>AvailableWhen</c> a condition. The caller's
/// audiences are evaluated as in production: tenant, user and system grants only, never the rehearsal's own grants.
/// </remarks>
public static class RehearsalBuilderAvailabilityExtensions
{
    extension(RehearsalBuilder builder)
    {
        /// <summary>
        /// Makes the rehearsal available to callers holding an audience.
        /// </summary>
        /// <typeparam name="TAudience">The audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalBuilder AvailableFor<TAudience>()
            where TAudience : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience>().Term));

        /// <summary>
        /// Makes the rehearsal available to callers holding any of two audiences.
        /// </summary>
        /// <typeparam name="TAudience1">The first audience.</typeparam>
        /// <typeparam name="TAudience2">The second audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalBuilder AvailableFor<TAudience1, TAudience2>()
            where TAudience1 : Audience
            where TAudience2 : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience1, TAudience2>().Term));

        /// <summary>
        /// Makes the rehearsal available to callers holding any of three audiences.
        /// </summary>
        /// <typeparam name="TAudience1">The first audience.</typeparam>
        /// <typeparam name="TAudience2">The second audience.</typeparam>
        /// <typeparam name="TAudience3">The third audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalBuilder AvailableFor<TAudience1, TAudience2, TAudience3>()
            where TAudience1 : Audience
            where TAudience2 : Audience
            where TAudience3 : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience1, TAudience2, TAudience3>().Term));

        /// <summary>
        /// Makes the rehearsal available to callers for whom an availability block holds.
        /// </summary>
        /// <typeparam name="TBlock">The <see cref="AvailabilityBlock"/>.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalBuilder Available<TBlock>()
            where TBlock : AvailabilityBlock => builder.Available(new RehearsalAvailabilityTerm(new AvailableAttribute<TBlock>().Term));

        /// <summary>
        /// Makes the rehearsal available when a condition holds.
        /// </summary>
        /// <typeparam name="TCondition">The <see cref="IAvailabilityCondition"/>.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalBuilder AvailableWhen<TCondition>()
            where TCondition : IAvailabilityCondition => builder.Available(new RehearsalAvailabilityTerm(new AvailableWhenAttribute<TCondition>().Term));
    }

    extension(RehearsalOverridesBuilder builder)
    {
        /// <summary>
        /// Gives the override permission to callers holding an audience.
        /// </summary>
        /// <typeparam name="TAudience">The audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalOverridesBuilder AvailableFor<TAudience>()
            where TAudience : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience>().Term));

        /// <summary>
        /// Gives the override permission to callers holding any of two audiences.
        /// </summary>
        /// <typeparam name="TAudience1">The first audience.</typeparam>
        /// <typeparam name="TAudience2">The second audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalOverridesBuilder AvailableFor<TAudience1, TAudience2>()
            where TAudience1 : Audience
            where TAudience2 : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience1, TAudience2>().Term));

        /// <summary>
        /// Gives the override permission to callers holding any of three audiences.
        /// </summary>
        /// <typeparam name="TAudience1">The first audience.</typeparam>
        /// <typeparam name="TAudience2">The second audience.</typeparam>
        /// <typeparam name="TAudience3">The third audience.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalOverridesBuilder AvailableFor<TAudience1, TAudience2, TAudience3>()
            where TAudience1 : Audience
            where TAudience2 : Audience
            where TAudience3 : Audience => builder.Available(new RehearsalAvailabilityTerm(new AvailableForAttribute<TAudience1, TAudience2, TAudience3>().Term));

        /// <summary>
        /// Gives the override permission to callers for whom an availability block holds.
        /// </summary>
        /// <typeparam name="TBlock">The <see cref="AvailabilityBlock"/>.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalOverridesBuilder Available<TBlock>()
            where TBlock : AvailabilityBlock => builder.Available(new RehearsalAvailabilityTerm(new AvailableAttribute<TBlock>().Term));

        /// <summary>
        /// Gives the override permission when a condition holds.
        /// </summary>
        /// <typeparam name="TCondition">The <see cref="IAvailabilityCondition"/>.</typeparam>
        /// <returns>The builder for continuation.</returns>
        public RehearsalOverridesBuilder AvailableWhen<TCondition>()
            where TCondition : IAvailabilityCondition => builder.Available(new RehearsalAvailabilityTerm(new AvailableWhenAttribute<TCondition>().Term));
    }
}
