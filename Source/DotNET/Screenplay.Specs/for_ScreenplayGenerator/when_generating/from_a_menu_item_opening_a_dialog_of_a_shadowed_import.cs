// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_a_menu_item_opening_a_dialog_of_a_shadowed_import : given.a_screen_with_routes
{
    void Establish()
    {
        Details = "import { DataPage } from '@cratis/components';\nimport { AuthorDetail } from './AuthorDetail';\nexport const AuthorDetails = () => <DataPage query={AuthorDetail} />;";
        Routes = RouteImports + "\nexport const App = () => <Routes><Route path=\"/authors/:id\" element={<Details />} /></Routes>;";
        Component = Imports + """

            import { useDialog } from '@cratis/arc.react/dialogs';
            import { AuthorDetails as Details } from '../Details/AuthorDetails';
            
            export const AuthorRetirement = ({ Details }: { Details: unknown }) => {
                const [Dialog, show] = useDialog(Details);
                return <DataPage title="Authors"><DataPage.MenuItems><DataPage.MenuItem command={() => show({ id: '42' })} /></DataPage.MenuItems></DataPage>;
            };
            """;
    }

    void Because() => GenerateNavigation();

    [Fact] void should_withhold_the_item() => Result.Source.Contains("dialog screen", StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_report_the_callback_as_unread() => Result.Diagnostics.Any(_ => _.Code == "SP0028" && _.Message.Contains("runs a callback", StringComparison.Ordinal)).ShouldBeTrue();
}
