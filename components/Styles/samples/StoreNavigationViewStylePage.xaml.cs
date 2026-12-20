// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Gallery.UI;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Styles.Samples;

public sealed partial class StoreNavigationViewStylePage : Page
{
    public StoreNavigationViewStylePage()
    {
        this.InitializeComponent();
        this.PageHeader.SetLinks(
        [
            GalleryLink.ForComponentDocumentation("styles", "#store-navigation-view"),
            GalleryLink.ForComponentSource("Styles"),
            GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Styles"),
        ]);
        this.NavigationExample.Xaml = """
                                      <!-- Merge after XamlControlsResources. -->
                                      <ResourceDictionary
                                          Source="ms-appx:///JPSoftworks.DesktopToolkit.Styles/Themes/StoreNavigationViewStyle.xaml" />

                                      <!-- Add to your page or window. -->
                                      <NavigationView x:Name="StoreNavigation" Style="{StaticResource StoreNavigationViewStyle}">
                                          <NavigationView.MenuItems>
                                              <NavigationViewItem Content="Home" Icon="Home" IsSelected="True" />
                                              <NavigationViewItem Content="Apps" Icon="AllApps" />
                                          </NavigationView.MenuItems>
                                          <NavigationView.FooterMenuItems>
                                              <NavigationViewItem Content="Library" Icon="Library" />
                                          </NavigationView.FooterMenuItems>
                                          <TextBlock Margin="24" Text="{Binding SelectedItem.Content, ElementName=StoreNavigation}" />
                                      </NavigationView>
                                      """;
    }
}
