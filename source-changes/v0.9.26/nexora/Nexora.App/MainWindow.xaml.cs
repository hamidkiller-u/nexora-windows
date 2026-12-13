using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.App.Views;
using Nexora.Core.Configuration;

namespace Nexora.App;

public partial class MainWindow : Window, IComponentConnector
{
	private bool _quitting;

	private bool _askingAboutColour;

	private Point _dragOrigin;

	private ServerRowViewModel? _dragging;

	private ServerRowViewModel? _carrying;

	private const double RailClosed = 56.0;

	private const double RailOpen = 186.0;

	private int _railMove;

	public TrayPresence? Tray { get; set; }

	public MainWindow()
	{
		InitializeComponent();
        _ = new ShellFileDrop(this, paths => _ = ImportFilePathsAsync(paths));
        Width = Math.Min(Width, Math.Max(MinWidth, SystemParameters.WorkArea.Width - 32));
        Height = Math.Min(Height, Math.Max(MinHeight, SystemParameters.WorkArea.Height - 32));
		DataContextChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			AttachColourPicker();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			AttachColourPicker();
		};
		Tabs.SelectionChanged += OnTabChanged;
		SettingsGroups.AddHandler(Expander.ExpandedEvent, new RoutedEventHandler(OnGroupExpanded));
		RefuseWheelOnDropdowns();
		PassTheWheelUp();
        ServerList.LostMouseCapture += (_, _) => CancelCapturedRowDrag();
		DataContextChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			if (DataContext is DashboardViewModel dashboardViewModel)
			{
				dashboardViewModel.ExitAddressReplaced -= OnExitAddressReplaced;
				dashboardViewModel.ExitAddressReplaced += OnExitAddressReplaced;
				dashboardViewModel.PropertyChanged -= OnDashboardPropertyChanged;
				dashboardViewModel.PropertyChanged += OnDashboardPropertyChanged;
			}
		};
	}

	protected override void OnPreviewKeyDown(KeyEventArgs e)
	{
		base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && _carrying != null && ServerList.IsMouseCaptured)
        {
            CancelCapturedRowDrag();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) != 0 && Clipboard.ContainsFileDropList())
        {
            _ = ImportClipboardFilesAsync();
            e.Handled = true;
            return;
        }
		if (e.Key == Key.C && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox) && DataContext is DashboardViewModel copyViewModel)
		{
			_ = copyViewModel.CopySelectedConfigAsync();
			e.Handled = true;
		}
		if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox) && DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.OfferClipboard();
		}
	}

	private void OnBetaContactClicked(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://t.me/hamiddrz")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex) when ((ex is Win32Exception || ex is InvalidOperationException) ? true : false)
		{
		}
	}

	

	

	

	private void OpenInBrowser(string url)
	{
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex) when ((ex is Win32Exception || ex is InvalidOperationException) ? true : false)
		{
		}
	}

	private void OnQuitClicked(object sender, RoutedEventArgs e)
	{
		QuitNow();
	}

	public void QuitNow()
	{
		_quitting = true;
		Hide();
		Close();
	}

	protected override void OnClosing(CancelEventArgs e)
	{
		base.OnClosing(e);
		if (_quitting || !(DataContext is DashboardViewModel dashboardViewModel))
		{
			return;
		}
		switch (dashboardViewModel.Settings.CloseBehaviour)
		{
		case CloseBehaviour.Quit:
		case CloseBehaviour.Ask:
		{
			CloseQuestionWindow closeQuestionWindow = new CloseQuestionWindow
			{
				Owner = this
			};
			if (closeQuestionWindow.ShowDialog() != true)
			{
                e.Cancel = true;
                return;
			}
			if (closeQuestionWindow.Remember)
			{
				dashboardViewModel.Settings.RememberCloseBehaviour(closeQuestionWindow.Choice);
			}
			if (closeQuestionWindow.Choice == CloseBehaviour.Quit)
			{
				_quitting = true;
				return;
			}
			break;
		}
		}
		if (Tray == null)
		{
			_quitting = true;
			return;
		}
		e.Cancel = true;
		Hide();
		Tray.Show(announce: true);
	}

	private void OnGroupExpanded(object sender, RoutedEventArgs e)
	{
		if (!(e.OriginalSource is Expander expander))
		{
			return;
		}
		foreach (object child in SettingsGroups.Children)
		{
			if (child is Expander expander2 && expander2 != expander)
			{
				expander2.IsExpanded = false;
			}
		}
	}

	private void OnTabChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.OriginalSource != Tabs)
		{
			return;
		}
		AnimateScreenArrival();
		if (_askingAboutColour || !(DataContext is DashboardViewModel dashboardViewModel) || !dashboardViewModel.Settings.Appearance.HasPendingColour)
		{
			return;
		}
		_askingAboutColour = true;
		try
		{
			ColourQuestionWindow colourQuestionWindow = new ColourQuestionWindow
			{
				Owner = this
			};
			if (colourQuestionWindow.ShowDialog() == true && colourQuestionWindow.Apply)
			{
				dashboardViewModel.Settings.Appearance.ApplyColourCommand.Execute(null);
			}
			else
			{
				dashboardViewModel.Settings.Appearance.CancelColourCommand.Execute(null);
			}
		}
		finally
		{
			_askingAboutColour = false;
		}
	}

	private void AnimateScreenArrival()
	{
		if (Tabs.Template?.FindName("Screen", Tabs) is FrameworkElement { RenderTransform: var renderTransform } frameworkElement)
		{
			if (!(renderTransform is TranslateTransform) || renderTransform.IsFrozen)
			{
				frameworkElement.RenderTransform = new TranslateTransform();
			}
			TranslateTransform translateTransform = frameworkElement.RenderTransform as TranslateTransform;
			DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(200L)));
			frameworkElement.BeginAnimation(UIElement.OpacityProperty, animation);
			if (translateTransform != null)
			{
				DoubleAnimation animation2 = new DoubleAnimation((FlowDirection == FlowDirection.RightToLeft) ? (-18) : 18, 0.0, new Duration(TimeSpan.FromMilliseconds(240L)))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				translateTransform.BeginAnimation(TranslateTransform.XProperty, animation2);
			}
		}
	}

	private void AttachColourPicker()
	{
		if (DataContext is DashboardViewModel dashboardViewModel && AccentPicker != null)
		{
			AppearanceViewModel appearance = dashboardViewModel.Settings.Appearance;
			AccentPicker.SetColour(string.IsNullOrWhiteSpace(appearance.PendingAccentHex) ? AppTheme.Resolve(dashboardViewModel.Settings.ThemeKey).Accent : appearance.PendingAccentHex);
			AccentPicker.ColourChanged -= OnAccentPicked;
			AccentPicker.ColourChanged += OnAccentPicked;
			AccentPicker.ColourAccepted -= OnAccentAccepted;
			AccentPicker.ColourAccepted += OnAccentAccepted;
			AccentPicker.ColourAbandoned -= OnAccentAbandoned;
			AccentPicker.ColourAbandoned += OnAccentAbandoned;
			appearance.PropertyChanged -= OnAppearanceChanged;
			appearance.PropertyChanged += OnAppearanceChanged;
			AccentPicker.ShowPending(appearance.HasPendingColour);
		}
	}

	private void OnAccentAccepted(object? sender, EventArgs e)
	{
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.Settings.Appearance.ApplyColourCommand.Execute(null);
		}
	}

	private void OnAccentAbandoned(object? sender, EventArgs e)
	{
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.Settings.Appearance.CancelColourCommand.Execute(null);
		}
	}

	private void OnAccentPicked(object? sender, Color colour)
	{
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.Settings.Appearance.PendingAccentHex = ColourPicker.ToHex(colour);
		}
	}

	private void OnAppearanceChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			if (e.PropertyName == "HasPendingColour")
			{
				AccentPicker.ShowPending(dashboardViewModel.Settings.Appearance.HasPendingColour);
			}
			else if (!(e.PropertyName != "PendingAccentHex"))
			{
				AccentPicker.ShowPending(dashboardViewModel.Settings.Appearance.HasPendingColour);
				string pendingAccentHex = dashboardViewModel.Settings.Appearance.PendingAccentHex;
				AccentPicker.SetColour(string.IsNullOrWhiteSpace(pendingAccentHex) ? AppTheme.Resolve(dashboardViewModel.Settings.ThemeKey).Accent : pendingAccentHex);
			}
		}
	}

	private void OnSpeedCanvasSizeChanged(object sender, SizeChangedEventArgs e)
	{
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.Speed.Canvas = e.NewSize;
		}
	}

	private void OnServerListMouseDown(object sender, MouseButtonEventArgs e)
	{
		_dragOrigin = e.GetPosition(null);
		_dragging = Keyboard.Modifiers == ModifierKeys.None ? RowUnder(e.OriginalSource as DependencyObject) : null;
	}

	private void OnServerListMouseMove(object sender, MouseEventArgs e)
	{
        if (_carrying != null && ServerList.IsMouseCaptured && ShellFileDrop.RequiresShellDrop)
        {
            var target = RowUnder(ServerList.InputHitTest(e.GetPosition(ServerList)) as DependencyObject);
            if (target != null && DataContext is DashboardViewModel vm && vm.DragOver(_carrying, target))
                Slide(ContainerFor(target));
            return;
        }
		if (_dragging == null || e.LeftButton != MouseButtonState.Pressed)
		{
			return;
		}
		Vector vector = e.GetPosition(null) - _dragOrigin;
		if (Math.Abs(vector.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(vector.Y) < SystemParameters.MinimumVerticalDragDistance)
		{
			return;
		}
		ServerRowViewModel dragging = _dragging;
		_dragging = null;
		_carrying = dragging;
		if (DataContext is DashboardViewModel dashboardViewModel)
		{
			dashboardViewModel.BeginDrag(dragging);
		}
		Lift(dragging, held: true);
        if (ShellFileDrop.RequiresShellDrop)
        {
            // Elevated windows use WM_DROPFILES for Explorer. Their OLE drop
            // target is deliberately revoked, so reorder rows using mouse capture.
            ServerList.CaptureMouse();
            return;
        }
		try
		{
			DragDrop.DoDragDrop(ServerList, dragging, DragDropEffects.Move);
		}
		finally
		{
			Lift(dragging, held: false);
			if (_carrying != null && DataContext is DashboardViewModel dashboardViewModel2)
			{
				dashboardViewModel2.CancelDrag();
			}
			_carrying = null;
		}
	}

	private void OnServerListDragOver(object sender, DragEventArgs e)
	{
		e.Effects = (e.Data.GetDataPresent(typeof(ServerRowViewModel)) ? DragDropEffects.Move : DragDropEffects.None);
		e.Handled = true;
		if (_carrying == null || !(DataContext is DashboardViewModel dashboardViewModel))
		{
			return;
		}
		ServerRowViewModel serverRowViewModel = RowUnder(e.OriginalSource as DependencyObject);
		if (serverRowViewModel != null && serverRowViewModel != _carrying)
		{
			ListBoxItem container = ContainerFor(serverRowViewModel);
			if (dashboardViewModel.DragOver(_carrying, serverRowViewModel))
			{
				Slide(container);
			}
		}
	}

	private async void OnServerListDrop(object sender, DragEventArgs e)
	{
		e.Handled = true;
		ServerRowViewModel serverRowViewModel = _carrying ?? (e.Data.GetData(typeof(ServerRowViewModel)) as ServerRowViewModel);
		_carrying = null;
		if (serverRowViewModel != null && DataContext is DashboardViewModel dashboardViewModel)
		{
			Lift(serverRowViewModel, held: false);
			await dashboardViewModel.EndDragAsync(serverRowViewModel);
		}
	}

	private static ServerRowViewModel? RowUnder(DependencyObject? source)
	{
		while (source != null)
		{
			if (source is ListBoxItem listBoxItem)
			{
				return listBoxItem.DataContext as ServerRowViewModel;
			}
			source = VisualTreeHelper.GetParent(source);
		}
		return null;
	}

	private ListBoxItem? ContainerFor(ServerRowViewModel row)
	{
		return ServerList.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
	}

	private void Lift(ServerRowViewModel? row, bool held)
	{
		if (row != null)
		{
			ListBoxItem listBoxItem = ContainerFor(row);
			if (listBoxItem != null)
			{
				DoubleAnimation animation = new DoubleAnimation(held ? 0.45 : 1.0, new Duration(TimeSpan.FromMilliseconds(120L)));
				listBoxItem.BeginAnimation(UIElement.OpacityProperty, animation);
			}
		}
	}

	private static void Slide(ListBoxItem? container)
	{
		if (container != null)
		{
			TranslateTransform shift = new TranslateTransform();
			container.RenderTransform = shift;
			DoubleAnimation doubleAnimation = new DoubleAnimation(18.0, 0.0, new Duration(TimeSpan.FromMilliseconds(160L)))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				shift.BeginAnimation(TranslateTransform.YProperty, null);
				shift.Y = 0.0;
			};
			shift.BeginAnimation(TranslateTransform.YProperty, doubleAnimation);
		}
	}

	private static void RefuseWheelOnDropdowns()
	{
		EventManager.RegisterClassHandler(typeof(ComboBox), Mouse.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnDropdownWheel));
	}

	private static void PassTheWheelUp()
	{
		EventManager.RegisterClassHandler(typeof(ScrollViewer), Mouse.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnScrollerWheel));
	}

	private static void OnScrollerWheel(object sender, MouseWheelEventArgs e)
	{
		if (!e.Handled && sender is ScrollViewer scrollViewer && (scrollViewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled || !(scrollViewer.ScrollableHeight > 0.0)))
		{
			e.Handled = true;
			MouseWheelEventArgs e2 = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
			{
				RoutedEvent = Mouse.MouseWheelEvent,
				Source = scrollViewer
			};
			if (VisualTreeHelper.GetParent(scrollViewer) is UIElement uIElement)
			{
				uIElement.RaiseEvent(e2);
			}
		}
	}

	private static void OnDropdownWheel(object sender, MouseWheelEventArgs e)
	{
		if (sender is ComboBox { IsDropDownOpen: false } comboBox)
		{
			e.Handled = true;
			MouseWheelEventArgs e2 = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
			{
				RoutedEvent = Mouse.MouseWheelEvent,
				Source = sender
			};
			(comboBox.Parent as UIElement)?.RaiseEvent(e2);
		}
	}

	private void OnExitAddressReplaced(object? sender, EventArgs e)
	{
		Dispatcher.BeginInvoke((Action)(() =>
		{
			string[] array = new string[2] { "ExitAddressText", "HomeExitAddressText" };
			foreach (string name in array)
			{
				if (FindName(name) is FrameworkElement element)
				{
					DialogMotion.Flip(element);
				}
			}
		}));
	}

	private void OnDashboardPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "CopyNotice" && DataContext is DashboardViewModel noticeViewModel)
		{
			ShowCopyNotice(noticeViewModel.CopyNotice);
		}
		if (e.PropertyName == "NavRailPinned")
		{
			UpdateRailWidth();
		}
	}

	private void ShowCopyNotice(string text)
	{
		TranslateTransform transform = CopyToast.RenderTransform as TranslateTransform;
		if (transform == null)
		{
			transform = new TranslateTransform();
			CopyToast.RenderTransform = transform;
			transform.Y = 14.0;
		}
		if (string.IsNullOrEmpty(text))
		{
			DoubleAnimation hide = new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(220L)))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseIn
				}
			};
			hide.Completed += (object? _, EventArgs _) => CopyToast.Visibility = Visibility.Collapsed;
			CopyToast.BeginAnimation(UIElement.OpacityProperty, hide);
			return;
		}
		CopyToast.Visibility = Visibility.Visible;
		DoubleAnimation fade = new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(170L)));
		DoubleAnimation rise = new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(230L)))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
		CopyToast.BeginAnimation(UIElement.OpacityProperty, fade);
		transform.BeginAnimation(TranslateTransform.YProperty, rise);
	}

	private void OnRailPointerChanged(object sender, MouseEventArgs e)
	{
		UpdateRailWidth();
	}

	private void UpdateRailWidth()
	{
		bool pinned = DataContext is DashboardViewModel { NavRailPinned: true };
		double wanted = ((NavRail.IsMouseOver || pinned) ? 186.0 : 56.0);
		int move = ++_railMove;
		DoubleAnimation doubleAnimation = new DoubleAnimation(wanted, new Duration(TimeSpan.FromMilliseconds(180L)))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			if (move == _railMove)
			{
				NavRail.BeginAnimation(FrameworkElement.WidthProperty, null);
				NavRail.Width = wanted;
			}
		};
		NavRail.BeginAnimation(FrameworkElement.WidthProperty, doubleAnimation);
		DoubleAnimation animation = new DoubleAnimation((wanted > 56.0) ? 0.35 : 0.0, new Duration(TimeSpan.FromMilliseconds(180L)));
		RailScrim.BeginAnimation(UIElement.OpacityProperty, animation);
	}

}
