// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleTombstoneLocation.given;

public class a_tombstone_location : Specification
{
    protected const string PostgreSql = "Host=localhost;Database=chronicle+es+bank+{namespace};Username=chronicle";

    protected string _connectionString;
    protected string _table;

    protected string Value(string key)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = _connectionString };
        return builder[key].ToString()!;
    }
}
