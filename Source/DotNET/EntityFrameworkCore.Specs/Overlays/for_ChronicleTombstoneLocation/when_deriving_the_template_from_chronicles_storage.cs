// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation;

public class when_deriving_the_template_from_chronicles_storage
{
    [Theory]
    [InlineData("Host=db;Database=chronicle;Username=chronicle", "Database", "chronicle+es+bank+{namespace}")]
    [InlineData("Server=db;Initial Catalog=chronicle;User Id=sa;TrustServerCertificate=true", "Initial Catalog", "chronicle+es+bank+{namespace}")]
    [InlineData("Server=db;Database=chronicle;User Id=sa;TrustServerCertificate=true", "Database", "chronicle+es+bank+{namespace}")]
    [InlineData("Data Source=/data/chronicle.db", "Data Source", "/data/chronicle+es+bank+{namespace}.db")]
    public void should_name_the_namespace_database_as_chronicle_does(string connectionDetails, string key, string expected)
    {
        var template = new DbConnectionStringBuilder { ConnectionString = ChronicleTombstoneLocation.TemplateFrom(connectionDetails, "bank") };
        template[key].ShouldEqual(expected);
    }

    [Theory]
    [InlineData("mongodb://localhost:27017", "bank")]
    [InlineData("", "bank")]
    [InlineData("Host=db;Database=chronicle", "")]
    public void should_not_derive_one_without_relational_storage_and_an_event_store(string connectionDetails, string eventStore) =>
        ChronicleTombstoneLocation.TemplateFrom(connectionDetails, eventStore).ShouldBeNull();
}
