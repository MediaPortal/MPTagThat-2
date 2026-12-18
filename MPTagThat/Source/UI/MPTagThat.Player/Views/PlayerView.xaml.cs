#region Copyright (C) 2026 Team MediaPortal
// Copyright (C) 2026 Team MediaPortal
// http://www.team-mediaportal.com
// 
// MPTagThat is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 2 of the License, or
// (at your option) any later version.
// 
// MPTagThat is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with MPTagThat. If not, see <http://www.gnu.org/licenses/>.
#endregion

#region

using MPTagThat.Player.Models;
using MPTagThat.Player.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

#endregion

namespace MPTagThat.Player.Views
{
  /// <summary>
  /// Interaction logic for PlayerView.xaml
  /// </summary>
  public partial class PlayerView : UserControl
  {
    private Point _dragStartPoint;
    private PlayerTrack _draggedTrack;

    public PlayerView()
    {
      InitializeComponent();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
      if (e.Key == Key.Enter && DataContext is PlayerViewModel viewModel)
      {
        viewModel.SearchDatabase();
        e.Handled = true;
      }
    }

    private void OnPlaylistPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
      _dragStartPoint = e.GetPosition(null);
      _draggedTrack = null;
      if (sender is ListView listView)
      {
        var item = ItemsControl.ContainerFromElement(listView, e.OriginalSource as DependencyObject) as ListViewItem;
        _draggedTrack = item?.DataContext as PlayerTrack;
      }
    }

    private void OnPlaylistPreviewMouseMove(object sender, MouseEventArgs e)
    {
      if (e.LeftButton != MouseButtonState.Pressed || _draggedTrack == null || sender is not ListView listView)
      {
        return;
      }

      var position = e.GetPosition(null);
      if (Math.Abs(position.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
          Math.Abs(position.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
      {
        return;
      }

      var draggedTrack = _draggedTrack;
      _draggedTrack = null;
      DragDrop.DoDragDrop(listView, new DataObject(typeof(PlayerTrack), draggedTrack), DragDropEffects.Move);
    }

    private void OnPlaylistDragOver(object sender, DragEventArgs e)
    {
      e.Effects = e.Data.GetDataPresent(typeof(PlayerTrack)) ? DragDropEffects.Move : DragDropEffects.None;
      e.Handled = true;
    }

    private void OnPlaylistDrop(object sender, DragEventArgs e)
    {
      if (sender is not ListView listView || DataContext is not PlayerViewModel viewModel)
      {
        return;
      }

      if (e.Data.GetData(typeof(PlayerTrack)) is not PlayerTrack dragged)
      {
        return;
      }

      var targetItem = ItemsControl.ContainerFromElement(listView, e.OriginalSource as DependencyObject) as ListViewItem;
      var target = targetItem?.DataContext as PlayerTrack;
      var insertAfter = false;
      if (targetItem != null)
      {
        var position = e.GetPosition(targetItem);
        insertAfter = position.Y > targetItem.ActualHeight / 2;
      }

      viewModel.MoveTrack(dragged, target, insertAfter);
      e.Handled = true;
    }

    private void OnSearchResultsMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
      if (sender is not ListView listView || DataContext is not PlayerViewModel viewModel)
      {
        return;
      }

      var item = ItemsControl.ContainerFromElement(listView, e.OriginalSource as DependencyObject) as ListViewItem;
      if (item?.DataContext is PlayerTrack track)
      {
        viewModel.AddSearchResultToPlaylist(track);
        e.Handled = true;
      }
    }

    private void OnPlaylistMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
      if (DataContext is PlayerViewModel viewModel)
      {
        viewModel.PlaySelected();
      }
    }

    private void OnSliderPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
      if (DataContext is PlayerViewModel viewModel)
      {
        viewModel.BeginSeek();
      }
    }

    private void OnSliderPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
      if (DataContext is PlayerViewModel viewModel)
      {
        viewModel.EndSeek();
      }
    }

    private void OnSliderLostMouseCapture(object sender, MouseEventArgs e)
    {
      if (DataContext is PlayerViewModel viewModel)
      {
        viewModel.EndSeek();
      }
    }
  }
}
