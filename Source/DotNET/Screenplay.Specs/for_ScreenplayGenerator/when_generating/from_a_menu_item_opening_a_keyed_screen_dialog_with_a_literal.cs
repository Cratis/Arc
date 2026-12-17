// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_menu_item_opening_a_keyed_screen_dialog_with_a_literal : given.a_screen_with_routes
{
    void Establish()
    {
        Details = "import { DataPage } from '@cratis/components';\nimport { AuthorDetail } from './AuthorDetail';\nexport const AuthorDetails = () => <DataPage query={AuthorDetail} />;";
        Routes = RouteImports + "\nexport const App = () => <Routes><Route path=\"/authors/:id\" element={<Details />} /></Routes>;";
        Component = Imports + """

            import { useDialog } from '@cratis/arc.react/dialogs';
            import { AuthorDetails as Details } from '../Details/AuthorDetails';
            export const AuthorRetirement = () => {
                const [Dialog, show] = useDialog(Details);
                return <DataPage title="Authors"><DataPage.MenuItems><DataPage.MenuItem command={() => show({ id: '42' })} /></DataPage.MenuItems></DataPage>;
            };
            """;
    }

    void Because() => GenerateNavigation();

    [Fact] void should_round_trip_and_bind() => AssertDocument();
    [Fact] void should_emit_a_screen_dialog_item() => Result.Source.ShouldContain("dialog screen Details.AuthorDetails");
    [Fact] void should_bind_the_key_to_the_literal() => Result.Source.ShouldContain("\"42\"");
    [Fact] void should_not_report_the_open_as_unwritten() => Result.Diagnostics.Any(_ => _.Code == "SP0077" && _.Message.Contains("opens", StringComparison.Ordinal)).ShouldBeFalse();
}
